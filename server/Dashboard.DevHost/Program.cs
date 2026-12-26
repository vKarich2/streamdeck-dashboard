// Development server for any OS: real protocol, fake track, volume and PC load, actions are only logged.
// The Chrome extension works for real: its track replaces the fake one.
using Microsoft.Extensions.Hosting;
using Dashboard.Core;

var folder = Path.Combine(Path.GetTempPath(), "dashboard-dev");
var pairing = new Pairing(folder);
var settings = Settings.Load(folder);
var browser = new BrowserPlayer();
var runner = new FakeRunner(browser);
var weather = new WeatherService(folder, new WeatherApi(WeatherApi.CreateHttp()), new NowhereLocator());
await using var app = DashboardServer.Build(settings, pairing, runner, weather, browser,
    panelFolder: Path.Combine(Directory.GetCurrentDirectory(), "web", "dist"));

var hub = (PanelHub)app.Services.GetService(typeof(PanelHub))!;
var fake = new MediaState("Тестовый трек", "Исполнитель", true, 0, 228, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
runner.VolumeChanged = volume => hub.SetState("volume", volume);
runner.SetVolume(40);

// Seven minutes of made-up load to start with, then it goes on live.
var history = new SystemHistory();
void Load(DateTimeOffset now)
{
    var wave = Math.Sin(now.ToUnixTimeSeconds() / 40.0) + Math.Sin(now.ToUnixTimeSeconds() / 13.0) / 2;
    var state = new SystemState(Math.Round(45 + 25 * wave), null, Math.Round(35 + 20 * wave), Math.Round(60 + 9 * wave), 11.2, 31.9);
    hub.SetState("system", state);
    hub.SetState("history", history.Add(state, now));
}
for (var ago = 420; ago > 0; ago -= 10) Load(DateTimeOffset.UtcNow.AddSeconds(-ago));
using var load = new Timer(_ => Load(DateTimeOffset.UtcNow), null, 0, 2000);

await app.StartAsync();
_ = Task.Run(async () =>
{
    while (true)
    {
        browser.Shown = browser.Read() is not null;
        hub.SetState("media", browser.Read() ?? fake);
        hub.SetState("cover", browser.Cover);
        await Task.Delay(500);
    }
});
_ = weather.RunAsync(state => hub.SetState("weather", state), app.Logger, app.Lifetime.ApplicationStopping);
Console.WriteLine($"http://localhost:{settings.Port}  настройки: {folder}");
Console.WriteLine($"Код привязки: {pairing.NewCode()}. Enter создаёт новый, Ctrl+C останавливает.");
_ = Task.Run(() =>
{
    while (Console.ReadLine() is not null) Console.WriteLine($"Код привязки: {pairing.NewCode()}");
});
await app.WaitForShutdownAsync();

/// <summary>Development machines have no common way to tell their location: choose a city on the panel.</summary>
sealed class NowhereLocator : ILocator
{
    public Task<Place?> LocateAsync(CancellationToken stop) => Task.FromResult<Place?>(null);
}

sealed class FakeRunner(BrowserPlayer browser) : IActionRunner
{
    private VolumeState _volume = new(0, false);
    public Action<VolumeState> VolumeChanged = _ => { };

    public void Run(PanelAction action)
    {
        Console.WriteLine($"Действие: {action}");
        MediaCommand? command = action is not KeysAction keys ? null : keys.Keys switch
        {
            "MediaPlayPause" => MediaCommand.PlayPause,
            "MediaNext" => MediaCommand.Next,
            "MediaPrevious" => MediaCommand.Previous,
            _ => null,
        };
        if (command is { } known && browser.Shown) browser.Send(known);
        if (action is KeysAction { Keys: "VolumeMute" }) VolumeChanged(_volume = _volume with { Muted = !_volume.Muted });
    }

    public void SetVolume(int level)
    {
        Console.WriteLine($"Громкость: {level}");
        VolumeChanged(_volume = new(level, _volume.Muted && level == 0));
    }
}
