using System.Net.WebSockets;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;

namespace Dashboard.Core;

/// <summary>Changes something on this PC. Throws with a user-facing message when it fails.</summary>
public interface IActionRunner
{
    void Run(PanelAction action);

    /// <param name="level">Volume of the whole PC, 0–100.</param>
    void SetVolume(int level);
}

/// <summary>Holds the current state and the connected panels. Wire format: docs/PROTOCOL.md.</summary>
public sealed class PanelHub
{
    private const int ProtocolVersion = 1;
    private const int MaxMessageBytes = 4096;
    private const WebSocketCloseStatus BadMessage = (WebSocketCloseStatus)4400;
    private const WebSocketCloseStatus NotPaired = (WebSocketCloseStatus)4401;
    private const WebSocketCloseStatus UnsupportedVersion = (WebSocketCloseStatus)4402;
    private static readonly TimeSpan HelloTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan PingInterval = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(2);
    private static readonly JsonSerializerOptions Json = JsonSerializerOptions.Web;

    private readonly Lock _gate = new();
    private readonly Dictionary<string, JsonNode?> _state = [];
    private readonly HashSet<Panel> _panels = [];
    private readonly Settings _settings;
    private readonly Pairing _pairing;
    private readonly IActionRunner _runner;
    private readonly WeatherService _weather;
    private readonly ILogger _log;

    public PanelHub(Settings settings, Pairing pairing, IActionRunner runner, WeatherService weather, ILogger<PanelHub> log)
    {
        (_settings, _pairing, _runner, _weather, _log) = (settings, pairing, runner, weather, log);
        pairing.Revoked += DropAll;
    }

    public int PanelCount
    {
        get { lock (_gate) return _panels.Count; }
    }

    /// <summary>Publishes a state topic to every panel if its value changed.</summary>
    public void SetState(string topic, object? value)
    {
        var node = JsonSerializer.SerializeToNode(value, Json);
        lock (_gate)
        {
            if (_state.TryGetValue(topic, out var old) && JsonNode.DeepEquals(old, node)) return;
            _state[topic] = node;
            var message = Serialize(new { type = "state", state = new Dictionary<string, JsonNode?> { [topic] = node } });
            foreach (var panel in _panels) panel.Send(message);
        }
    }

    public async Task ServeAsync(WebSocket socket, CancellationToken stop)
    {
        using var panel = new Panel(stop);
        var writing = WriteAsync(socket, panel);
        try
        {
            if (await GreetAsync(socket, panel)) await ReadAsync(socket, panel);
        }
        catch (BadMessageException e)
        {
            _log.LogWarning("Panel sent a bad message: {Reason}", e.Message);
            panel.Close(BadMessage, e.Message);
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException)
        {
            _log.LogDebug("Panel connection ended: {Reason}", e.Message);
        }
        finally
        {
            lock (_gate) _panels.Remove(panel);
            panel.Close(WebSocketCloseStatus.NormalClosure, "");
            await writing;
        }
    }

    private async Task<bool> GreetAsync(WebSocket socket, Panel panel)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(panel.Cut);
        timeout.CancelAfter(HelloTimeout);
        if (await ReceiveAsync(socket, timeout.Token) is not { } hello) return false;
        if (Text(hello, "type") != "hello") throw new BadMessageException("hello expected");
        if (hello["v"] is not JsonValue v || !v.TryGetValue(out int version) || version != ProtocolVersion)
        {
            panel.Close(UnsupportedVersion, "unsupported version");
            return false;
        }

        // Under the lock DropAll takes, so a panel cannot slip in while its token is being revoked.
        lock (_gate)
        {
            if (!_pairing.IsPaired(Text(hello, "token")))
            {
                panel.Close(NotPaired, "not paired");
                return false;
            }
            panel.Send(Serialize(new
            {
                type = "welcome",
                v = ProtocolVersion,
                nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                actions = _settings.Actions.Select(a => new { id = a.Key, title = a.Value.Title }),
                state = _state,
            }));
            _panels.Add(panel);
            return true;
        }
    }

    private async Task ReadAsync(WebSocket socket, Panel panel)
    {
        while (await ReceiveAsync(socket, panel.Cut) is { } message)
        {
            if (panel.Closed) return;
            var id = Text(message, "id", maxLength: 64);
            panel.Send(Serialize(Text(message, "type") switch
            {
                "action" => await RunActionAsync(id, Text(message, "action")),
                "volume" => await SetVolumeAsync(id, Text(message, "target"), Level(message)),
                "searchCity" => await SearchCityAsync(id, Text(message, "query", maxLength: 100), panel.Cut),
                "setCity" => SetCity(id, message),
                _ => throw new BadMessageException("unknown type"),
            }));
        }
    }

    private Task<object> RunActionAsync(string id, string name) =>
        _settings.Actions.TryGetValue(name, out var action)
            ? TryAsync(id, name, () => _runner.Run(action))
            : Task.FromResult(Failure(id, "unknown_action", "Такого действия нет в настройках"));

    private Task<object> SetVolumeAsync(string id, string target, int level) =>
        target == VolumeState.Master
            ? TryAsync(id, "volume", () => _runner.SetVolume(level))
            : Task.FromResult(Failure(id, "unknown_target", "Такого регулятора громкости нет"));

    private async Task<object> TryAsync(string id, string name, Action work)
    {
        try
        {
            await Task.Run(work);
            return new { type = "result", id, ok = true };
        }
        catch (Exception e)
        {
            _log.LogError(e, "Action {Action} failed", name);
            return Failure(id, "failed", e.Message);
        }
    }

    private async Task<object> SearchCityAsync(string id, string query, CancellationToken stop)
    {
        try
        {
            return new { type = "result", id, ok = true, cities = await _weather.SearchAsync(query, stop) };
        }
        catch (Exception e) when (WeatherService.IsServiceFailure(e, stop))
        {
            _log.LogWarning("City search failed: {Reason}", e.Message);
            return Failure(id, "failed", "Поиск города недоступен. Проверь интернет на компьютере");
        }
    }

    private object SetCity(string id, JsonObject message)
    {
        if (!message.TryGetPropertyValue("city", out var city)) throw new BadMessageException("city expected");
        var chosen = city switch
        {
            null => null,
            JsonObject c => new City(Text(c, "name", maxLength: 100), Number(c, "lat", 90), Number(c, "lon", 180)),
            _ => throw new BadMessageException("city must be an object or null"),
        };
        try
        {
            _weather.Choose(chosen);
            return new { type = "result", id, ok = true };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _log.LogError(e, "City was not saved");
            return Failure(id, "failed", "Не удалось сохранить город");
        }
    }

    private static object Failure(string id, string code, string message) =>
        new { type = "result", id, ok = false, error = new { code, message } };

    /// <summary>The only writer to the socket: queued messages, pings when idle, then the close frame.</summary>
    private static async Task WriteAsync(WebSocket socket, Panel panel)
    {
        var ping = Serialize(new { type = "ping" });
        try
        {
            while (true)
            {
                var (message, close) = await panel.NextAsync(PingInterval);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(panel.Cut);
                timeout.CancelAfter(SendTimeout);
                if (close is { } reason)
                {
                    await socket.CloseOutputAsync(reason.Status, reason.Text, timeout.Token);
                    panel.CutOff(CloseTimeout);
                    return;
                }
                await socket.SendAsync(message ?? ping, WebSocketMessageType.Text, true, timeout.Token);
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException)
        {
            panel.CutOff(TimeSpan.Zero);
        }
    }

    private void DropAll()
    {
        lock (_gate)
            foreach (var panel in _panels) panel.Close(NotPaired, "revoked");
    }

    /// <summary>Returns the next message, or null when the panel closed the connection.</summary>
    private static async Task<JsonObject?> ReceiveAsync(WebSocket socket, CancellationToken stop)
    {
        var buffer = new byte[MaxMessageBytes];
        var length = 0;
        while (true)
        {
            var part = await socket.ReceiveAsync(buffer.AsMemory(length), stop);
            if (part.MessageType == WebSocketMessageType.Close) return null;
            if (part.MessageType != WebSocketMessageType.Text) throw new BadMessageException("text expected");
            length += part.Count;
            if (part.EndOfMessage) break;
            if (length == buffer.Length) throw new BadMessageException("message is too long");
        }
        try
        {
            return JsonNode.Parse(buffer.AsSpan(0, length), documentOptions: new() { AllowDuplicateProperties = false })
                as JsonObject ?? throw new BadMessageException("object expected");
        }
        catch (JsonException)
        {
            throw new BadMessageException("invalid JSON");
        }
    }

    private static string Text(JsonObject message, string field, int maxLength = int.MaxValue) =>
        message[field] is JsonValue value && value.TryGetValue(out string? text) && text.Length <= maxLength
            ? text
            : throw new BadMessageException($"{field} expected");

    private static int Level(JsonObject message) =>
        message["level"] is JsonValue value && value.TryGetValue(out int level) && level is >= 0 and <= 100
            ? level
            : throw new BadMessageException("level from 0 to 100 expected");

    private static double Number(JsonObject message, string field, double limit) =>
        message[field] is JsonValue value && value.TryGetValue(out double number) && Math.Abs(number) <= limit
            ? number
            : throw new BadMessageException($"{field} expected");

    private static byte[] Serialize(object message) => JsonSerializer.SerializeToUtf8Bytes(message, Json);

    private sealed class BadMessageException(string message) : Exception(message);

    private readonly record struct CloseReason(WebSocketCloseStatus Status, string Text);

    /// <summary>One connected panel: its outgoing queue and its off switch.</summary>
    private sealed class Panel(CancellationToken stop) : IDisposable
    {
        private readonly Channel<byte[]> _outgoing = Channel.CreateBounded<byte[]>(64);
        private readonly CancellationTokenSource _cut = CancellationTokenSource.CreateLinkedTokenSource(stop);
        private CloseReason _reason;

        /// <summary>Cancelled when the connection must end now, without a close frame.</summary>
        public CancellationToken Cut => _cut.Token;
        public bool Closed => _outgoing.Reader.Completion.IsCompleted;

        /// <summary>Never blocks. A panel too slow to keep up is cut off; it reconnects and gets a full snapshot.</summary>
        public void Send(byte[] message)
        {
            if (!_outgoing.Writer.TryWrite(message) && !Closed) CutOff(TimeSpan.Zero);
        }

        /// <summary>Closes politely after the queued messages. Only the first reason counts.</summary>
        public void Close(WebSocketCloseStatus status, string text)
        {
            lock (_outgoing)
            {
                if (_reason != default) return;
                _reason = new(status, text);
                _outgoing.Writer.Complete();
            }
        }

        /// <summary>Returns a message, or why to close, or neither if nothing came in time.</summary>
        public async Task<(byte[]? Message, CloseReason? Close)> NextAsync(TimeSpan patience)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cut);
            timeout.CancelAfter(patience);
            try { return (await _outgoing.Reader.ReadAsync(timeout.Token), null); }
            catch (ChannelClosedException) { return (null, _reason); }
            catch (OperationCanceledException) when (!Cut.IsCancellationRequested) { return (null, null); }
        }

        public void CutOff(TimeSpan delay) => _cut.CancelAfter(delay);

        public void Dispose() => _cut.Dispose();
    }
}
