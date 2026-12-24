// Development server for any OS: real protocol, fake track, actions are only logged.
using Microsoft.Extensions.Hosting;
using Dashboard.Core;

var folder = Path.Combine(Path.GetTempPath(), "dashboard-dev");
var pairing = new Pairing(folder);
var settings = Settings.Load(folder);
await using var app = DashboardServer.Build(settings, pairing, new LoggingRunner(),
    panelFolder: Path.Combine(Directory.GetCurrentDirectory(), "web", "dist"));

var hub = (PanelHub)app.Services.GetService(typeof(PanelHub))!;
hub.SetState("media", new MediaState("Тестовый трек", "Исполнитель", true, 0, 228,
    DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));

await app.StartAsync();
Console.WriteLine($"http://localhost:{settings.Port}  настройки: {folder}");
Console.WriteLine($"Код привязки: {pairing.NewCode()}. Enter создаёт новый, Ctrl+C останавливает.");
_ = Task.Run(() =>
{
    while (Console.ReadLine() is not null) Console.WriteLine($"Код привязки: {pairing.NewCode()}");
});
await app.WaitForShutdownAsync();

sealed class LoggingRunner : IActionRunner
{
    public void Run(PanelAction action) => Console.WriteLine($"Действие: {action}");
}
