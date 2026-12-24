using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Dashboard.Core;

namespace Dashboard.App;

internal sealed class WindowsActionRunner : IActionRunner
{
    public void Run(PanelAction action)
    {
        switch (action)
        {
            case KeysAction keys:
                Press(KeyChord.Parse(keys.Keys));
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
