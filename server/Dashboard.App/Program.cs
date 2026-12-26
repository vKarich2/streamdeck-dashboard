using System.Net.Sockets;
using System.Runtime.InteropServices;
using Dashboard.App;
using Dashboard.Core;
using Microsoft.AspNetCore.Connections;
using Microsoft.Extensions.DependencyInjection;

internal static class Program
{
    /// <summary>Autostart passes it: the PC should not greet the user with a window at every sign-in.</summary>
    public const string BackgroundFlag = "--background";
    private const string ShowSignal = @"Local\Dashboard.App.Show";

    [STAThread]
    private static void Main(string[] args)
    {
        var background = args.Contains(BackgroundFlag);
        using var mutex = new Mutex(initiallyOwned: true, @"Local\Dashboard.App", out var first);
        if (!first)
        {
            if (background) return;
            if (EventWaitHandle.TryOpenExisting(ShowSignal, out var running))
            {
                AllowSetForegroundWindow(AnyProcess);
                using (running) running.Set();
            }
            else ShowError("Dashboard уже запущен. Значок находится в трее.");
            return;
        }
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignal);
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

            using (var desktop = new Desktop(settings, pairing, hub, folder, show, background)) Application.Run(desktop);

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

    private const int AnyProcess = -1;

    /// <summary>Without it Windows would only flash the running program's window in the taskbar.</summary>
    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);

    private static void ShowError(string text) =>
        MessageBox.Show(text, "Dashboard", MessageBoxButtons.OK, MessageBoxIcon.Error);
}
