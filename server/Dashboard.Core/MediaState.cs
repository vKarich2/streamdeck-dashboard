namespace Dashboard.Core;

/// <summary>The "media" topic. PositionSec was true at PositionAtMs, by this PC's clock.</summary>
public sealed record MediaState(
    string Title, string Artist, bool Playing, double? PositionSec, double? DurationSec, long? PositionAtMs,
    string Source = MediaState.Pc)
{
    public const string Pc = "pc";
    public const string Browser = "browser";
    public const string Phone = "phone";

    /// <summary>What plays wins, the earlier in the list the better. If nothing plays, the last shown source stays.</summary>
    public static MediaState? Pick(string? shown, params ReadOnlySpan<MediaState?> sources)
    {
        MediaState? paused = null;
        foreach (var media in sources)
        {
            if (media is { Playing: true }) return media;
            if (paused is null || media?.Source == shown) paused = media ?? paused;
        }
        return paused;
    }
}
