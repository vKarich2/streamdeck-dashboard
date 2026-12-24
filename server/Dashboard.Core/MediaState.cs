namespace Dashboard.Core;

/// <summary>The "media" topic. PositionSec was true at PositionAtMs, by this PC's clock.</summary>
public sealed record MediaState(
    string Title, string Artist, bool Playing, double? PositionSec, double? DurationSec, long? PositionAtMs,
    string Source = MediaState.Pc)
{
    public const string Pc = "pc";
    public const string Phone = "phone";

    /// <summary>What plays wins, the PC first. If nothing plays, the last shown source stays.</summary>
    public static MediaState? Pick(MediaState? pc, MediaState? phone, string? shown)
    {
        if (pc is { Playing: true }) return pc;
        if (phone is { Playing: true }) return phone;
        return shown == Phone ? phone ?? pc : pc ?? phone;
    }
}
