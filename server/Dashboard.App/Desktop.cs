using System.Diagnostics;
using Dashboard.Core;
using Microsoft.Win32;

namespace Dashboard.App;

/// <summary>What the user sees on the PC: the window and the tray icon. Closing the window ends the program.</summary>
internal sealed class Desktop : ApplicationContext
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "Dashboard";

    private readonly NotifyIcon _icon;
    private readonly MainWindow _window;
    private readonly RegisteredWaitHandle _showRequests;

    /// <param name="show">Set by a second copy of the program instead of starting.</param>
    /// <param name="background">Start with the tray icon only.</param>
    public Desktop(Settings settings, Pairing pairing, PanelHub hub, string folder, EventWaitHandle show, bool background)
    {
        // A moved folder or an entry without the background flag would otherwise stay in the registry.
        if (Autostart) Autostart = true;

        var autostart = new ToolStripMenuItem("Запускать вместе с Windows") { CheckOnClick = true, Checked = Autostart };
        autostart.CheckedChanged += (_, _) => Autostart = autostart.Checked;

        var menu = new ContextMenuStrip();
        menu.Items.Add("Открыть окно с кодом", null, (_, _) => _window!.Reveal());
        menu.Items.Add("Отвязать все планшеты", null, (_, _) => Revoke(pairing));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Открыть настройки", null,
            (_, _) => Process.Start("notepad.exe", $"\"{Settings.PathIn(folder)}\""));
        menu.Items.Add("Доступ к местоположению", null, (_, _) => Open("ms-settings:privacy-location"));
        menu.Items.Add(autostart);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Выход", null, (_, _) => ExitThread());

        var picture = Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? SystemIcons.Application;
        _window = new MainWindow(settings.Port, pairing, hub, () => Open($"http://localhost:{settings.Port}")) { Icon = picture };
        _window.FormClosed += (_, _) => ExitThread();
        _icon = new NotifyIcon { Icon = picture, Text = "Dashboard", ContextMenuStrip = menu, Visible = true };
        _icon.DoubleClick += (_, _) => _window.Reveal();

        // Reading Handle creates the hidden window, so that the request can reach the UI thread.
        _ = _window.Handle;
        _showRequests = ThreadPool.RegisterWaitForSingleObject(show, (_, _) =>
        {
            try { _window.BeginInvoke(_window.Reveal); }
            catch (InvalidOperationException) { } // The program is closing.
        }, null, Timeout.Infinite, executeOnlyOnce: false);

        if (!background) _window.Reveal();
    }

    private static void Open(string address) =>
        Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });

    private static void Revoke(Pairing pairing)
    {
        if (MessageBox.Show("Все планшеты придётся привязать заново. Продолжить?", "Отвязать все планшеты",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
            pairing.RevokeAll();
    }

    private static bool Autostart
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(RunValue) is not null;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue(RunValue, $"\"{Environment.ProcessPath}\" {Program.BackgroundFlag}");
            else key.DeleteValue(RunValue, throwOnMissingValue: false);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _showRequests.Unregister(null);
            _icon.Dispose();
            _window.Dispose();
        }
        base.Dispose(disposing);
    }
}
