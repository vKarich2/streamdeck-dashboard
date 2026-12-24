// Development server for any OS: real protocol, fake track, actions are only logged.
using Microsoft.Extensions.Hosting;
using Dashboard.Core;

var folder = Path.Combine(Path.GetTempPath(), "dashboard-dev");
var pairing = new Pairing(folder);
var settings = Settings.Load(folder);
var weather = new WeatherService(folder, new WeatherApi(WeatherApi.CreateHttp()), new NowhereLocator());
await using var app = DashboardServer.Build(settings, pairing, new LoggingRunner(), weather,
    panelFolder: Path.Combine(Directory.GetCurrentDirectory(), "web", "dist"));

var hub = (PanelHub)app.Services.GetService(typeof(PanelHub))!;
hub.SetState("media", new MediaState("Тестовый трек", "Исполнитель", true, 0, 228,
    DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));

await app.StartAsync();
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
    public Task<(double Lat, double Lon)?> LocateAsync(CancellationToken stop) => Task.FromResult<(double, double)?>(null);
}

sealed class LoggingRunner : IActionRunner
{
    public void Run(PanelAction action) => Console.WriteLine($"Действие: {action}");
}
