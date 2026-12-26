using System.Globalization;
using System.Text;

namespace Dashboard.Core;

/// <summary>
/// Reads what an iPhone reports through the Apple Media Service over Bluetooth LE.
/// Format: https://developer.apple.com/library/archive/documentation/CoreBluetooth/Reference/AppleMediaService_Reference/
/// </summary>
public sealed class AppleMedia
{
    public static readonly Guid Service = new("89D3502B-0F36-433A-8EF4-C502AD55F8DC");
    public static readonly Guid RemoteCommand = new("9B3C81D8-57B1-4A8A-B8DF-0E56F7CA51C2");
    public static readonly Guid EntityUpdate = new("2F7CABCE-808D-411F-9A0C-BB92BA96C102");
    public static readonly Guid EntityAttribute = new("C6B2F38C-23AB-46D8-A6AB-A3A870BBD5D7");

    private const byte Player = 0, PlaybackInfo = 1;
    private const byte Track = 2, Artist = 0, Title = 2, Duration = 3;

    /// <summary>Written to EntityUpdate to start receiving updates.</summary>
    public static readonly byte[][] Subscriptions = [[Player, PlaybackInfo], [Track, Artist, Title, Duration]];

    private readonly Lock _gate = new();
    private string _title = "", _artist = "";
    private double? _duration, _elapsed;
    private double _rate;
    private bool _playing;
    private long _elapsedAtMs;

    /// <summary>True when the phone cut the value short: read it whole and pass it to <see cref="Set"/>.</summary>
    public static bool IsTruncated(ReadOnlySpan<byte> update) => update.Length >= 3 && (update[2] & 1) != 0;

    /// <param name="update">Entity, attribute, flags, then the value.</param>
    public void Apply(ReadOnlySpan<byte> update, long nowMs)
    {
        if (update.Length >= 3) Set(update[0], update[1], update[3..], nowMs);
    }

    public void Set(byte entity, byte attribute, ReadOnlySpan<byte> value, long nowMs)
    {
        var text = Encoding.UTF8.GetString(value);
        lock (_gate)
        {
            switch (entity, attribute)
            {
                case (Track, Title): _title = text; break;
                case (Track, Artist): _artist = text; break;
                case (Track, Duration): _duration = Number(text) is > 0 and var seconds ? seconds : null; break;
                case (Player, PlaybackInfo):
                    // "state,rate,elapsed", all three empty when no player is open.
                    var parts = text.Split(',');
                    _playing = parts[0] == "1";
                    _rate = parts.Length > 1 ? Number(parts[1]) ?? 0 : 0;
                    _elapsed = parts.Length > 2 ? Number(parts[2]) : null;
                    _elapsedAtMs = nowMs;
                    break;
            }
        }
    }

    /// <summary>Returns null when the phone has no track.</summary>
    public MediaState? Read(long nowMs)
    {
        lock (_gate)
        {
            if (_title == "" && _artist == "") return null;
            var (position, at) = (_elapsed, _elapsedAtMs);
            // The panel counts in real seconds, so a podcast at 1.5x has to be counted here.
            if (_playing && _rate != 1 && position is { } elapsed)
                (position, at) = (elapsed + (nowMs - at) / 1000.0 * _rate, nowMs);
            return new MediaState(_title, _artist, _playing, position, _duration,
                position is null ? null : at, MediaState.Phone);
        }
    }

    private static double? Number(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
        && double.IsFinite(number) ? number : null;
}

/// <summary>Commands to a player outside Windows. The values are those an iPhone accepts.</summary>
public enum MediaCommand : byte
{
    PlayPause = 2,
    Next = 3,
    Previous = 4,
}
