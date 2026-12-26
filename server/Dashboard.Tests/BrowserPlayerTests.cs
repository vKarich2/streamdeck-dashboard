using System.Net.WebSockets;
using System.Text;
using System.Text.Json.Nodes;
using Dashboard.Core;
using Microsoft.AspNetCore.Builder;

namespace Dashboard.Tests;

/// <summary>Talks to a real server the way the Chrome extension does.</summary>
public sealed class BrowserPlayerTests : IAsyncLifetime
{
    private readonly TempFolder _folder = new();
    private readonly CancellationTokenSource _timeout = new(TimeSpan.FromSeconds(30));
    private readonly BrowserPlayer _browser = new();
    private WebApplication _app = null!;

    private sealed class NoRunner : IActionRunner
    {
        public void Run(PanelAction action) { }
        public void SetVolume(int level) { }
    }

    public async Task InitializeAsync()
    {
        var weather = new WeatherService(_folder.Path, new FakeWeb().Api, new FakeLocator());
        _app = DashboardServer.Build(new Settings { Port = 0, Actions = [] }, new Pairing(_folder.Path), new NoRunner(), weather, _browser, _folder.Path);
        await _app.StartAsync();
    }

    public async Task DisposeAsync()
    {
        await _app.DisposeAsync();
        _timeout.Dispose();
        _folder.Dispose();
    }

    private async Task<ClientWebSocket> ConnectAsync(string origin = BrowserPlayer.Origin)
    {
        var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Origin", origin);
        await socket.ConnectAsync(new Uri(_app.Urls.Single().Replace("http://0.0.0.0", "ws://127.0.0.1") + "/browser"), _timeout.Token);
        return socket;
    }

    private Task SendAsync(ClientWebSocket socket, string text) =>
        socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, _timeout.Token);

    private Task SendTrackAsync(ClientWebSocket socket, int position, bool playing = true) =>
        SendAsync(socket, $$$"""{"type":"track","track":{"title":"Трек","artist":"Кто-то","playing":{{{(playing ? "true" : "false")}}},"positionSec":{{{position}}},"durationSec":200}}""");

    private async Task<JsonNode> ReceiveAsync(ClientWebSocket socket)
    {
        var buffer = new byte[1024];
        var part = await socket.ReceiveAsync(buffer, _timeout.Token);
        return JsonNode.Parse(buffer.AsSpan(0, part.Count))!;
    }

    private async Task<int> CloseCodeAsync(ClientWebSocket socket)
    {
        while (true)
        {
            var part = await socket.ReceiveAsync(new byte[1024], _timeout.Token);
            if (part.MessageType == WebSocketMessageType.Close) return (int)part.CloseStatus!;
        }
    }

    private async Task UntilAsync(Func<bool> done)
    {
        while (!done()) await Task.Delay(10, _timeout.Token);
    }

    [Theory]
    [InlineData("https://open.spotify.com")]
    [InlineData("chrome-extension://aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task Other_origins_are_refused(string origin) =>
        await Assert.ThrowsAsync<WebSocketException>(() => ConnectAsync(origin));

    [Fact]
    public async Task Track_and_cover_arrive_and_go_away_with_the_browser()
    {
        using (var socket = await ConnectAsync())
        {
            Assert.Equal("read", (string?)(await ReceiveAsync(socket))["type"]);
            await SendTrackAsync(socket, 5);
            await SendAsync(socket, """{"type":"cover","cover":"data:image/jpeg;base64,AAAA"}""");
            await UntilAsync(() => _browser.Cover is not null);
            Assert.Equal(new MediaState("Трек", "Кто-то", true, 5, 200, _browser.Read()!.PositionAtMs, "browser"), _browser.Read());
        }
        await UntilAsync(() => _browser.Read() is null && _browser.Cover is null);
    }

    [Fact]
    public async Task Status_tells_why_there_is_no_cover()
    {
        Assert.Equal("not connected", _browser.Status);
        using var socket = await ConnectAsync();
        await SendTrackAsync(socket, 5);
        await SendAsync(socket, """{"type":"cover","cover":null,"problem":"HTTP 404"}""");
        await UntilAsync(() => _browser.Status == "no cover, HTTP 404");
        await SendAsync(socket, """{"type":"track","track":null,"problem":"bar no"}""");
        await UntilAsync(() => _browser.Status == "connected, no track, bar no");
    }

    [Fact]
    public async Task Starting_point_changes_only_on_a_seek_or_a_pause()
    {
        using var socket = await ConnectAsync();
        await SendTrackAsync(socket, 5);
        await UntilAsync(() => _browser.Read() is not null);
        var first = _browser.Read();

        await SendTrackAsync(socket, 6);
        await SendAsync(socket, """{"type":"cover","cover":"data:image/jpeg;base64,AAAA"}""");
        await UntilAsync(() => _browser.Cover is not null);
        Assert.Same(first, _browser.Read());

        await SendTrackAsync(socket, 90);
        await UntilAsync(() => _browser.Read()!.PositionSec == 90);
        await SendTrackAsync(socket, 91, playing: false);
        await UntilAsync(() => _browser.Read() is { Playing: false, PositionSec: 91 });
    }

    [Fact]
    public async Task Commands_reach_the_browser_only_while_it_is_connected()
    {
        Assert.Throws<InvalidOperationException>(() => _browser.Send(MediaCommand.Next));
        using var socket = await ConnectAsync();
        await ReceiveAsync(socket);
        _browser.Send(MediaCommand.PlayPause);
        JsonNode message;
        do message = await ReceiveAsync(socket); while ((string?)message["type"] == "read");
        Assert.Equal("""{"type":"command","command":"playPause"}""", message.ToJsonString());
    }

    [Theory]
    [InlineData("{")]
    [InlineData("""{"type":"x"}""")]
    [InlineData("""{"type":"track","track":{"artist":"без названия"}}""")]
    [InlineData("""{"type":"cover","cover":"https://example.com/a.jpg"}""")]
    [InlineData("""{"type":"cover","cover":"data:image/jpeg;base64,\"onerror="}""")]
    public async Task Bad_messages_close_the_connection(string text)
    {
        using var socket = await ConnectAsync();
        await SendAsync(socket, text);
        Assert.Equal(4400, await CloseCodeAsync(socket));
    }

    [Fact]
    public async Task Second_browser_is_turned_away_until_the_first_leaves()
    {
        using var first = await ConnectAsync();
        await ReceiveAsync(first);
        using var second = await ConnectAsync();
        Assert.Equal(4409, await CloseCodeAsync(second));
    }
}
