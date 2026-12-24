using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json.Nodes;
using Dashboard.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace Dashboard.Tests;

/// <summary>Talks to a real server over real sockets, the way the panel does.</summary>
public sealed class ServerTests : IAsyncLifetime
{
    private sealed class FakeRunner : IActionRunner
    {
        public readonly List<PanelAction> Ran = [];
        public void Run(PanelAction action)
        {
            if (action is OpenAction) throw new InvalidOperationException("не открылось");
            Ran.Add(action);
        }

        public readonly List<int> Volumes = [];
        public void SetVolume(int level)
        {
            if (level == 13) throw new InvalidOperationException("нет звука");
            Volumes.Add(level);
        }
    }

    private readonly TempFolder _folder = new();
    private readonly FakeRunner _runner = new();
    private readonly HttpClient _http = new();
    private readonly CancellationTokenSource _timeout = new(TimeSpan.FromSeconds(30));
    private readonly FakeWeb _web = new();
    private readonly BrowserPlayer _browser = new();
    private Pairing _pairing = null!;
    private WeatherService _weather = null!;
    private WebApplication _app = null!;

    public async Task InitializeAsync()
    {
        _pairing = new Pairing(_folder.Path);
        _weather = new WeatherService(_folder.Path, _web.Api, new FakeLocator());
        File.WriteAllText(Path.Combine(_folder.Path, "index.html"), "<h1>panel</h1>");
        _app = Build(_folder.Path);
        await _app.StartAsync();
        _http.BaseAddress = new Uri(Address(_app));
    }

    private WebApplication Build(string panelFolder)
    {
        var settings = new Settings
        {
            Port = 0,
            Actions = new()
            {
                ["lock"] = new LockAction { Title = "Замок" },
                ["broken"] = new OpenAction { Title = "Сломано", Target = "x" },
            },
        };
        return DashboardServer.Build(settings, _pairing, _runner, _weather, _browser, panelFolder);
    }

    private static string Address(WebApplication app) => app.Urls.Single().Replace("0.0.0.0", "127.0.0.1");

    public async Task DisposeAsync()
    {
        await _app.DisposeAsync();
        _http.Dispose();
        _timeout.Dispose();
        _folder.Dispose();
    }

    private PanelHub Hub => _app.Services.GetRequiredService<PanelHub>();

    private async Task<ClientWebSocket> ConnectAsync(string? hello = null)
    {
        var socket = new ClientWebSocket();
        await socket.ConnectAsync(new Uri(_http.BaseAddress!.ToString().Replace("http", "ws") + "ws"), _timeout.Token);
        await SendAsync(socket, hello ?? $$"""{"type":"hello","v":1,"token":"{{_pairing.Redeem(_pairing.NewCode())}}"}""");
        return socket;
    }

    private Task SendAsync(ClientWebSocket socket, string text) =>
        socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, _timeout.Token);

    private async Task<JsonNode> ReceiveAsync(ClientWebSocket socket)
    {
        var buffer = new byte[65536];
        var part = await socket.ReceiveAsync(buffer, _timeout.Token);
        Assert.Equal(WebSocketMessageType.Text, part.MessageType);
        return JsonNode.Parse(buffer.AsSpan(0, part.Count))!;
    }

    private async Task AssertClosedAsync(ClientWebSocket socket, int code)
    {
        var part = await socket.ReceiveAsync(new byte[65536], _timeout.Token);
        Assert.Equal(WebSocketMessageType.Close, part.MessageType);
        Assert.Equal(code, (int)part.CloseStatus!);
    }

    [Fact]
    public async Task Pairing_over_http_gives_a_token_that_opens_the_socket()
    {
        var wrong = await _http.PostAsJsonAsync("/api/pair", new { code = "nope" });
        Assert.Equal(HttpStatusCode.Forbidden, wrong.StatusCode);

        var right = await _http.PostAsJsonAsync("/api/pair", new { code = _pairing.NewCode() });
        var token = (await right.Content.ReadFromJsonAsync<JsonObject>())!["token"];
        using var socket = await ConnectAsync($$"""{"type":"hello","v":1,"token":"{{token}}"}""");
        Assert.Equal("welcome", (string?)(await ReceiveAsync(socket))["type"]);
    }

    [Fact]
    public async Task Welcome_has_actions_and_snapshot_then_only_changes_arrive()
    {
        Hub.SetState("media", new MediaState("A", "B", true, 1.5, 10, 7));
        using var socket = await ConnectAsync();
        var welcome = await ReceiveAsync(socket);
        Assert.Equal("""[{"id":"lock","title":"Замок"},{"id":"broken","title":"Сломано"}]""",
            welcome["actions"]!.ToJsonString(new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        Assert.Equal("""{"title":"A","artist":"B","playing":true,"positionSec":1.5,"durationSec":10,"positionAtMs":7,"source":"pc"}""",
            welcome["state"]!["media"]!.ToJsonString());

        Hub.SetState("media", new MediaState("A", "B", true, 1.5, 10, 7)); // unchanged, must not be sent
        Hub.SetState("media", null);
        Assert.Equal("""{"type":"state","state":{"media":null}}""", (await ReceiveAsync(socket)).ToJsonString());
    }

    [Fact]
    public async Task Actions_run_and_report_results()
    {
        using var socket = await ConnectAsync();
        await ReceiveAsync(socket);

        await SendAsync(socket, """{"type":"action","id":"1","action":"lock"}""");
        Assert.Equal("""{"type":"result","id":"1","ok":true}""", (await ReceiveAsync(socket)).ToJsonString());
        Assert.IsType<LockAction>(Assert.Single(_runner.Ran));

        await SendAsync(socket, """{"type":"action","id":"2","action":"broken"}""");
        var failed = await ReceiveAsync(socket);
        Assert.Equal("failed", (string?)failed["error"]!["code"]);
        Assert.Equal("не открылось", (string?)failed["error"]!["message"]);

        await SendAsync(socket, """{"type":"action","id":"3","action":"format c:"}""");
        Assert.Equal("unknown_action", (string?)(await ReceiveAsync(socket))["error"]!["code"]);
    }

    [Fact]
    public async Task Volume_changes_and_reports_results()
    {
        using var socket = await ConnectAsync();
        await ReceiveAsync(socket);

        await SendAsync(socket, """{"type":"volume","id":"1","target":"master","level":40}""");
        Assert.Equal("""{"type":"result","id":"1","ok":true}""", (await ReceiveAsync(socket)).ToJsonString());
        Assert.Equal([40], _runner.Volumes);

        await SendAsync(socket, """{"type":"volume","id":"2","target":"master","level":13}""");
        Assert.Equal("нет звука", (string?)(await ReceiveAsync(socket))["error"]!["message"]);

        await SendAsync(socket, """{"type":"volume","id":"3","target":"spotify","level":40}""");
        Assert.Equal("unknown_target", (string?)(await ReceiveAsync(socket))["error"]!["code"]);
        Assert.Equal([40], _runner.Volumes);
    }

    [Theory]
    [InlineData("101")]
    [InlineData("-1")]
    [InlineData("40.5")]
    [InlineData("\"40\"")]
    [InlineData("null")]
    public async Task Volume_outside_the_scale_is_refused(string level)
    {
        using var socket = await ConnectAsync();
        await ReceiveAsync(socket);
        await SendAsync(socket, $$"""{"type":"volume","id":"1","target":"master","level":{{level}}}""");
        await AssertClosedAsync(socket, 4400);
        Assert.Empty(_runner.Volumes);
    }

    [Theory]
    [InlineData("""{"type":"hello","v":1,"token":"wrong"}""", 4401)]
    [InlineData("""{"type":"hello","v":2,"token":"wrong"}""", 4402)]
    [InlineData("""{"type":"action","id":"1","action":"lock"}""", 4400)]
    [InlineData("""{"type":"hello","type":"hello","v":1}""", 4400)]
    [InlineData("[]", 4400)]
    [InlineData("nonsense", 4400)]
    public async Task Bad_first_message_closes_without_running_anything(string hello, int code)
    {
        using var socket = await ConnectAsync(hello);
        await AssertClosedAsync(socket, code);
        Assert.Empty(_runner.Ran);
    }

    [Fact]
    public async Task City_is_searched_and_chosen_from_the_panel()
    {
        using var socket = await ConnectAsync();
        await ReceiveAsync(socket);

        await SendAsync(socket, """{"type":"searchCity","id":"1","query":"Каз"}""");
        var found = (await ReceiveAsync(socket))["cities"]![0]!;
        Assert.Equal("Казань", (string?)found["name"]);
        Assert.Equal("Татарстан, Россия", (string?)found["region"]);

        await SendAsync(socket, $$"""{"type":"setCity","id":"2","city":{{found.ToJsonString()}}}""");
        Assert.True((bool)(await ReceiveAsync(socket))["ok"]!);
        Assert.True(File.Exists(Path.Combine(_folder.Path, "city.json")));

        await SendAsync(socket, """{"type":"setCity","id":"3","city":null}""");
        Assert.True((bool)(await ReceiveAsync(socket))["ok"]!);
        Assert.False(File.Exists(Path.Combine(_folder.Path, "city.json")));

        _web.Down = true;
        await SendAsync(socket, """{"type":"searchCity","id":"4","query":"Каз"}""");
        Assert.Equal("failed", (string?)(await ReceiveAsync(socket))["error"]!["code"]);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"city":"Казань"}""")]
    [InlineData("""{"city":{"name":"Казань"}}""")]
    [InlineData("""{"city":{"name":"Казань","lat":91,"lon":0}}""")]
    [InlineData("""{"city":{"name":"Казань","lat":"55","lon":49}}""")]
    public async Task Malformed_city_is_refused(string body)
    {
        using var socket = await ConnectAsync();
        await ReceiveAsync(socket);
        await SendAsync(socket, body.Insert(1, "\"type\":\"setCity\",\"id\":\"1\"" + (body == "{}" ? "" : ",")));
        await AssertClosedAsync(socket, 4400);
    }

    [Fact]
    public async Task Oversized_message_is_refused()
    {
        using var socket = await ConnectAsync();
        await ReceiveAsync(socket);
        await SendAsync(socket, new string('x', 5000));
        await AssertClosedAsync(socket, 4400);
    }

    [Fact]
    public async Task Revoking_disconnects_a_live_panel()
    {
        using var socket = await ConnectAsync();
        await ReceiveAsync(socket);
        _pairing.RevokeAll();
        await AssertClosedAsync(socket, 4401);
    }

    [Fact]
    public async Task Idle_connection_gets_pings()
    {
        using var socket = await ConnectAsync();
        await ReceiveAsync(socket);
        Assert.Equal("""{"type":"ping"}""", (await ReceiveAsync(socket)).ToJsonString());
    }

    [Fact]
    public async Task Panel_files_are_served_or_a_stub_is_shown()
    {
        var page = await _http.GetAsync("/");
        Assert.Equal("<h1>panel</h1>", await page.Content.ReadAsStringAsync());
        Assert.True(page.Headers.CacheControl!.NoCache);

        await using var bare = Build(Path.Combine(_folder.Path, "missing"));
        await bare.StartAsync();
        Assert.Contains("ещё не собраны", await _http.GetStringAsync(Address(bare)));
    }

    [Theory]
    [InlineData("192.168.1.5", true)]
    [InlineData("::ffff:10.0.0.2", true)]
    [InlineData("172.31.0.1", true)]
    [InlineData("127.0.0.1", true)]
    [InlineData("172.32.0.1", false)]
    [InlineData("8.8.8.8", false)]
    [InlineData("2001:db8::1", false)]
    public void Only_local_addresses_are_allowed(string address, bool expected) =>
        Assert.Equal(expected, LocalNetwork.Contains(IPAddress.Parse(address)));
}
