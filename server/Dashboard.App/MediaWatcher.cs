using Dashboard.Core;
using Windows.Media.Control;

namespace Dashboard.App;

/// <summary>Publishes the track Windows shows in its own media controls.</summary>
internal static class MediaWatcher
{
    // shortcut: polls once a second, switch to session events if the delay is ever noticeable.
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    public static async Task RunAsync(PanelHub hub, CancellationToken stop)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            do
            {
                hub.SetState("media", await ReadAsync());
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
            return new MediaState(track.Title, track.Artist, playing,
                timed ? timeline.Position.TotalSeconds : null,
                timed ? timeline.EndTime.TotalSeconds : null,
                timed ? timeline.LastUpdatedTime.ToUnixTimeMilliseconds() : null);
        }
        catch (Exception)
        {
            // Windows reports a player closing mid-call in many ways; the next tick reads the new state.
            return null;
        }
    }
}
