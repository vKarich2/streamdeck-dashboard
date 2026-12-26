using System.Buffers.Text;
using System.Net.WebSockets;
using System.Text.Json;
using System.Threading.Channels;

namespace Dashboard.Core;

/// <summary>
/// The track in a browser tab of Spotify, also when it plays on another device, such as an iPhone.
/// The other end is the Chrome extension in extension/. Wire format: docs/PROTOCOL.md.
/// </summary>
public sealed class BrowserPlayer
{
    /// <summary>Fixed by "key" in extension/manifest.json. A web page cannot fake it, so other sites are kept out.</summary>
    public const string Origin = "chrome-extension://djbimldjimjojghocahibnemppcmdhnc";

    private const WebSocketCloseStatus BadMessage = (WebSocketCloseStatus)4400;
    private const WebSocketCloseStatus Busy = (WebSocketCloseStatus)4409;
    private const string CoverStart = "data:image/jpeg;base64,";
    private const int MaxMessageBytes = 100_000;
    private const int MaxTextLength = 300;
    private const int MaxProblemLength = 60;
    /// <summary>The page shows whole seconds and may be late, so a smaller difference is not a seek.</summary>
    private const double SeekSeconds = 2;
    private static readonly TimeSpan ReadInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Silence = TimeSpan.FromSeconds(10);
    private static readonly byte[] ReadRequest = Serialize(new { type = "read" });

    private sealed record Track(string? Title, string? Artist, bool Playing, double? PositionSec, double? DurationSec);
    private sealed record Message(string? Type, Track? Track, string? Cover, string? Problem);

    private int _connected;
    private double? _shownPosition;
    private volatile MediaState? _media;
    private volatile string? _cover;
    private volatile string? _problem;
    private volatile string? _trackProblem;
    private volatile Channel<byte[]>? _commands;

    /// <summary>Whether the panel shows this track now, so its buttons must control the tab.</summary>
    public volatile bool Shown;

    public MediaState? Read() => _media;

    /// <summary>A data URL, or null.</summary>
    public string? Cover => _cover;

    /// <summary>For the log: the connection, the track and why there is no cover. Has no track names.</summary>
    public string Status => _commands is null ? "not connected"
        : _media is null ? $"connected, no track, {_trackProblem ?? "not asked yet"}"
        : _cover is not null ? "cover received"
        : $"no cover, {_problem ?? "not sent yet"}";

    public void Send(MediaCommand command)
    {
        var name = JsonNamingPolicy.CamelCase.ConvertName(command.ToString());
        if (_commands?.Writer.TryWrite(Serialize(new { type = "command", command = name })) != true)
            throw new InvalidOperationException("Вкладка Spotify отключилась");
    }

    public async Task ServeAsync(WebSocket socket, CancellationToken stop)
    {
        // shortcut: one browser at a time, the first one wins.
        if (Interlocked.CompareExchange(ref _connected, 1, 0) != 0)
        {
            await socket.CloseOutputAsync(Busy, "another browser is connected", stop);
            return;
        }
        using var cut = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var commands = _commands = Channel.CreateBounded<byte[]>(8);
        var writing = WriteAsync(socket, commands.Reader, cut);
        try
        {
            while (await ReceiveAsync(socket, cut.Token) is { } message) Apply(message);
        }
        catch (Exception e) when (e is JsonException or FormatException)
        {
            cut.Cancel();
            await writing;
            using var patience = new CancellationTokenSource(Silence);
            try { await socket.CloseOutputAsync(BadMessage, "bad message", patience.Token); }
            catch (Exception late) when (late is WebSocketException or OperationCanceledException) { }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException) { }
        finally
        {
            cut.Cancel();
            await writing;
            (_commands, _media, _cover, _problem, _trackProblem) = (null, null, null, null, null);
            Volatile.Write(ref _connected, 0);
        }
    }

    /// <summary>Asks for the track every second: timers in a hidden tab are slowed down to one a minute.</summary>
    private static async Task WriteAsync(WebSocket socket, ChannelReader<byte[]> commands, CancellationTokenSource cut)
    {
        try
        {
            while (true)
            {
                await socket.SendAsync(ReadRequest, WebSocketMessageType.Text, true, cut.Token);
                using var pause = CancellationTokenSource.CreateLinkedTokenSource(cut.Token);
                pause.CancelAfter(ReadInterval);
                try
                {
                    // A command is followed by a new read, so the panel sees its effect sooner.
                    await socket.SendAsync(await commands.ReadAsync(pause.Token), WebSocketMessageType.Text, true, cut.Token);
                    await Task.Delay(ReadInterval / 4, cut.Token);
                }
                catch (OperationCanceledException) when (!cut.IsCancellationRequested) { }
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException) { cut.Cancel(); }
    }

    private static async Task<Message?> ReceiveAsync(WebSocket socket, CancellationToken stop)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(stop);
        patience.CancelAfter(Silence);
        var buffer = new byte[MaxMessageBytes];
        var length = 0;
        while (true)
        {
            var part = await socket.ReceiveAsync(buffer.AsMemory(length), patience.Token);
            if (part.MessageType == WebSocketMessageType.Close) return null;
            length += part.Count;
            if (part.EndOfMessage) break;
            if (length == buffer.Length) throw new FormatException("message is too long");
        }
        return JsonSerializer.Deserialize<Message>(buffer.AsSpan(0, length), JsonSerializerOptions.Web)
            ?? throw new FormatException("object expected");
    }

    private void Apply(Message message)
    {
        switch (message.Type)
        {
            case "track":
                _trackProblem = Known(message.Problem);
                Set(message.Track, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                break;
            case "cover":
                if (message.Cover is { } cover
                    && !(cover.StartsWith(CoverStart, StringComparison.Ordinal) && Base64.IsValid(cover.AsSpan(CoverStart.Length))))
                    throw new FormatException("cover must be a JPEG data URL");
                _cover = message.Cover;
                _problem = Known(message.Problem);
                break;
            default:
                throw new FormatException("unknown type");
        }
    }

    private static string? Known(string? problem) => problem is { Length: > MaxProblemLength } ? "unknown" : problem;

    private void Set(Track? track, long nowMs)
    {
        if (track is null)
        {
            _media = null;
            return;
        }
        if (track is not { Title.Length: > 0 and <= MaxTextLength, Artist.Length: <= MaxTextLength })
            throw new FormatException("title and artist expected");
        var next = new MediaState(track.Title, track.Artist, track.Playing, track.PositionSec, track.DurationSec,
            track.PositionSec is null ? null : nowMs, MediaState.Browser);

        // The panel counts the seconds itself, so the old starting point is kept until something really changes.
        if (_media is { PositionSec: { } from, PositionAtMs: { } at } old
            && next with { PositionSec = from, PositionAtMs = at } == old
            && next.PositionSec is { } position)
        {
            var expected = old.Playing ? from + (nowMs - at) / 1000.0 : from;
            // The same number as before means the page has not redrawn it, which is normal for a hidden tab.
            if (position == _shownPosition || Math.Abs(position - expected) <= SeekSeconds) next = old;
        }
        _shownPosition = track.PositionSec;
        _media = next;
    }

    private static byte[] Serialize(object message) => JsonSerializer.SerializeToUtf8Bytes(message, JsonSerializerOptions.Web);
}
