using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Dashboard.Core;

namespace Dashboard.App;

internal sealed class WindowsActionRunner(BrowserPlayer browser, Phone phone) : IActionRunner
{
    public void Run(PanelAction action)
    {
        switch (action)
        {
            case KeysAction keys:
                var chord = KeyChord.Parse(keys.Keys);
                var command = CommandFor(chord);
                if (command is { } forBrowser && browser.Shown) browser.Send(forBrowser);
                else if (command is { } forPhone && phone.Shown) phone.Send(forPhone);
                else Press(chord);
                break;
            case OpenAction open:
                Open(open);
                break;
            case LockAction:
                if (!LockWorkStation()) throw new Win32Exception();
                break;
            default:
                throw new NotSupportedException($"Неизвестный тип действия {action.GetType().Name}");
        }
    }

    public void SetVolume(int level) => SystemVolume.Set(level);

    private static void Open(OpenAction open)
    {
        try
        {
            using var process = Process.Start(
                new ProcessStartInfo(open.Target, open.Arguments) { UseShellExecute = true });
        }
        catch (Win32Exception e)
        {
            throw new InvalidOperationException($"Не удалось открыть {open.Target}: {e.Message}", e);
        }
    }

    /// <summary>Media keys reach only players on this PC, so others need their own command.</summary>
    private static MediaCommand? CommandFor(ushort[] chord) => chord switch
    {
        [0xB0] => MediaCommand.Next, // VK_MEDIA_NEXT_TRACK
        [0xB1] => MediaCommand.Previous, // VK_MEDIA_PREV_TRACK
        [0xB3] => MediaCommand.PlayPause, // VK_MEDIA_PLAY_PAUSE
        _ => null,
    };

    private static void Press(ushort[] keys)
    {
        Input[] inputs = [.. keys.Select(k => Key(k, up: false)), .. keys.Reverse().Select(k => Key(k, up: true))];
        if (SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>()) != inputs.Length)
            throw new Win32Exception();
    }

    private static Input Key(ushort code, bool up) => new()
    {
        Type = 1, // INPUT_KEYBOARD
        Keyboard = new()
        {
            Code = code,
            Flags = (up ? 2u : 0) | (IsExtended(code) ? 1u : 0), // KEYEVENTF_KEYUP, KEYEVENTF_EXTENDEDKEY
        },
    };

    /// <summary>Navigation, Win, PrintScreen, volume and media keys; without the flag arrows act as the numpad.</summary>
    private static bool IsExtended(ushort code) => code is >= 0x21 and <= 0x28 or 0x2C or 0x2D or 0x2E or 0x5B
        or >= 0xAD and <= 0xB3;

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public KeyboardInput Keyboard;
    }

    /// <summary>KEYBDINPUT, padded to the size of MOUSEINPUT, the largest member of the native union.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort Code;
        public ushort Scan;
        public uint Flags;
        public uint Time;
        public nint ExtraInfo;
        private readonly ulong _padding;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool LockWorkStation();
}
