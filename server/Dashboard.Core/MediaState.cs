namespace Dashboard.Core;

/// <summary>The "media" topic. PositionSec was true at PositionAtMs, by this PC's clock.</summary>
public sealed record MediaState(
    string Title, string Artist, bool Playing, double? PositionSec, double? DurationSec, long? PositionAtMs);
