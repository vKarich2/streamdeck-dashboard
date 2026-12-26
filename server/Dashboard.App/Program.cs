using System.Net.Sockets;
using Dashboard.App;
using Dashboard.Core;
using Microsoft.AspNetCore.Connections;
using Microsoft.Extensions.DependencyInjection;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(initiallyOwned: true, @"Local\Dashboard.App", out var first);
        if (!first)
        {
            ShowError("Dashboard уже запущен. Значок находится в трее.");
            return;
        }
        ApplicationConfiguration.Initialize();

        try
        {
            var folder = Settings.DefaultFolder;
            var settings = Settings.Load(folder);
            var pairing = new Pairing(folder);
            var phone = new Phone(folder);
            var browser = new BrowserPlayer();
            var weather = new WeatherService(folder, new WeatherApi(WeatherApi.CreateHttp()), new WindowsLocator());
            var app = DashboardServer.Build(settings, pairing, new WindowsActionRunner(browser, phone), weather, browser,
                Path.Combine(AppContext.BaseDirectory, "wwwroot"));

            // Task.Run keeps continuations off the UI thread, so waiting here cannot deadlock.
            Task.Run(() => app.StartAsync()).GetAwaiter().GetResult();
            using var stop = new CancellationTokenSource();
            var hub = app.Services.GetRequiredService<PanelHub>();
            var watching = Task.WhenAll(
                Task.Run(() => MediaWatcher.RunAsync(hub, browser, phone, new StepLog(Path.Combine(folder, "media.log")), stop.Token)),
                Task.Run(() => phone.RunAsync(stop.Token)),
                Task.Run(() => VolumeWatcher.RunAsync(hub, stop.Token)),
                Task.Run(() => SystemWatcher.RunAsync(hub, stop.Token)),
                Task.Run(() => weather.RunAsync(state => hub.SetState("weather", state), app.Logger, stop.Token)));

            using (var tray = new Tray(settings, pairing, folder)) Application.Run(tray);

            stop.Cancel();
            Task.Run(async () =>
            {
                await watching;
                await app.DisposeAsync();
            }).GetAwaiter().GetResult();
        }
        catch (Exception e) when (e is SocketException or IOException { InnerException: AddressInUseException })
        {
            ShowError($"Порт занят или закрыт системой. Укажи другой в файле {Settings.PathIn(Settings.DefaultFolder)}"
                + $"\n\n{e.Message}");
        }
        catch (Exception e) when (e is SettingsException or UnauthorizedAccessException or IOException)
        {
            ShowError(e.Message);
        }
    }

    private static void ShowError(string text) =>
        MessageBox.Show(text, "Dashboard", MessageBoxButtons.OK, MessageBoxIcon.Error);
}
