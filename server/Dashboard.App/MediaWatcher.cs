using Dashboard.Core;
using Windows.Media.Control;

namespace Dashboard.App;

/// <summary>Publishes the track Windows shows in its own media controls, or the one on the phone.</summary>
internal static class MediaWatcher
{
    // shortcut: polls once a second, switch to session events if the delay is ever noticeable.
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    public static async Task RunAsync(PanelHub hub, Phone phone, CancellationToken stop)
    {
        using var timer = new PeriodicTimer(Interval);
        string? shown = null;
        try
        {
            do
            {
                var media = MediaState.Pick(await ReadAsync(), phone.Read(), shown);
                shown = media?.Source;
                phone.Shown = shown == MediaState.Phone;
                hub.SetState("media", media);
            } while (await timer.WaitForNextTickAsync(stop));
        }
        catch (OperationCanceledException) { }
    }

    private static async Task<MediaState?> ReadAsync()
    {
        try
        {
            var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            if (manager.GetCurrentSession() is not { } session) return null;
            var track = await session.TryGetMediaPropertiesAsync();
            var timeline = session.GetTimelineProperties();
            var playing = session.GetPlaybackInfo().PlaybackStatus
                == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var timed = timeline.EndTime > TimeSpan.Zero;
            // Some players leave this at its zero, year 1601: counting from it would show every track as finished.
            var updated = timeline.LastUpdatedTime;
            return new MediaState(track.Title, track.Artist, playing,
                timed ? timeline.Position.TotalSeconds : null,
                timed ? timeline.EndTime.TotalSeconds : null,
                timed && updated > DateTimeOffset.UnixEpoch ? updated.ToUnixTimeMilliseconds() : null);
        }
        catch (Exception)
        {
            // Windows reports a player closing mid-call in many ways; the next tick reads the new state.
            return null;
        }
    }
}
