using System.Diagnostics;
using Dashboard.Core;
using Microsoft.Win32;

namespace Dashboard.App;

/// <summary>The tray icon and its menu: the program's only window on the PC.</summary>
internal sealed class Tray : ApplicationContext
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "Dashboard";

    private readonly NotifyIcon _icon;

    public Tray(Settings settings, Pairing pairing, string folder)
    {
        var autostart = new ToolStripMenuItem("Запускать вместе с Windows") { CheckOnClick = true, Checked = Autostart };
        autostart.CheckedChanged += (_, _) => Autostart = autostart.Checked;

        var menu = new ContextMenuStrip();
        menu.Items.Add("Подключить планшет", null, (_, _) => ShowCode(settings, pairing));
        menu.Items.Add("Отвязать все планшеты", null, (_, _) => Revoke(pairing));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Открыть настройки", null,
            (_, _) => Process.Start("notepad.exe", $"\"{Settings.PathIn(folder)}\""));
        menu.Items.Add("Доступ к местоположению", null,
            (_, _) => Process.Start(new ProcessStartInfo("ms-settings:privacy-location") { UseShellExecute = true }));
        menu.Items.Add(autostart);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Выход", null, (_, _) => ExitThread());

        _icon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "Dashboard",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.DoubleClick += (_, _) => ShowCode(settings, pairing);
    }

    private static void ShowCode(Settings settings, Pairing pairing)
    {
        var code = pairing.NewCode();
        var addresses = LocalNetwork.Addresses().Select(a => $"http://{a}:{settings.Port}").ToArray();
        var where = addresses.Length > 0 ? string.Join("\n", addresses) : "Локальная сеть не найдена";
        MessageBox.Show(
            $"Открой на планшете:\n{where}\n\nКод: {code[..3]} {code[3..]}\n\n"
            + $"Код действует {Pairing.CodeLifetime.TotalMinutes:0} минут и подходит один раз.",
            "Подключить планшет", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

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
            if (value) key.SetValue(RunValue, $"\"{Environment.ProcessPath}\"");
            else key.DeleteValue(RunValue, throwOnMissingValue: false);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _icon.Dispose();
        base.Dispose(disposing);
    }
}
