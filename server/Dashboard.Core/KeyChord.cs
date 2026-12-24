namespace Dashboard.Core;

/// <summary>Parses "Ctrl+Shift+S" into Windows virtual key codes, in press order.</summary>
public static class KeyChord
{
    private static readonly Dictionary<string, ushort> Named = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Ctrl"] = 0xA2, ["Shift"] = 0xA0, ["Alt"] = 0xA4, ["Win"] = 0x5B,
        ["Enter"] = 0x0D, ["Esc"] = 0x1B, ["Tab"] = 0x09, ["Space"] = 0x20, ["Backspace"] = 0x08,
        ["Insert"] = 0x2D, ["Delete"] = 0x2E, ["Home"] = 0x24, ["End"] = 0x23,
        ["PageUp"] = 0x21, ["PageDown"] = 0x22,
        ["Left"] = 0x25, ["Up"] = 0x26, ["Right"] = 0x27, ["Down"] = 0x28,
        ["PrintScreen"] = 0x2C, ["Pause"] = 0x13, ["CapsLock"] = 0x14,
        ["Plus"] = 0xBB, ["Comma"] = 0xBC, ["Minus"] = 0xBD, ["Period"] = 0xBE,
        ["Semicolon"] = 0xBA, ["Slash"] = 0xBF, ["Backquote"] = 0xC0,
        ["BracketLeft"] = 0xDB, ["Backslash"] = 0xDC, ["BracketRight"] = 0xDD, ["Quote"] = 0xDE,
        ["VolumeMute"] = 0xAD, ["VolumeDown"] = 0xAE, ["VolumeUp"] = 0xAF,
        ["MediaNext"] = 0xB0, ["MediaPrevious"] = 0xB1, ["MediaStop"] = 0xB2, ["MediaPlayPause"] = 0xB3,
    };

    public static ushort[] Parse(string text)
    {
        var keys = text.Split('+', StringSplitOptions.TrimEntries).Select(Key).ToArray();
        if (keys.Distinct().Count() != keys.Length)
            throw new FormatException($"клавиша повторяется в «{text}»");
        return keys;
    }

    private static ushort Key(string name)
    {
        if (Named.TryGetValue(name, out var code)) return code;
        if (name.Length == 1 && char.IsAsciiLetterOrDigit(name[0])) return char.ToUpperInvariant(name[0]);
        if (name.Length is 2 or 3 && name[0] is 'F' or 'f'
            && int.TryParse(name.AsSpan(1), out var n) && n is >= 1 and <= 24)
            return (ushort)(0x6F + n);
        throw new FormatException($"неизвестная клавиша «{name}»");
    }
}
