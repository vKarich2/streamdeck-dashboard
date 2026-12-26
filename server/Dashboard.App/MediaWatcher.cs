using Dashboard.Core;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace Dashboard.App;

/// <summary>Publishes the track Windows shows in its own media controls, the one in a Spotify tab, or the one on the phone.</summary>
internal static class MediaWatcher
{
    // shortcut: polls once a second, switch to session events if the delay is ever noticeable.
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    /// <param name="Picture">The cover as the player gave it, not read yet.</param>
    private sealed record Track(MediaState Media, IRandomAccessStreamReference? Picture);

    public static async Task RunAsync(PanelHub hub, BrowserPlayer browser, Phone phone, StepLog log, CancellationToken stop)
    {
        using var timer = new PeriodicTimer(Interval);
        string? shown = null;
        var covers = new CoverReader();
        try
        {
            do
            {
                var pc = await ReadAsync();
                var media = MediaState.Pick(shown, pc?.Media, browser.Read(), phone.Read());
                shown = media?.Source;
                browser.Shown = shown == MediaState.Browser;
                phone.Shown = shown == MediaState.Phone;
                hub.SetState("media", media);
                var cover = shown switch
                {
                    // Chrome may give Windows a track without its picture, but the tab still has it.
                    MediaState.Pc => await covers.ReadAsync(pc?.Picture)
                        ?? (browser.Read()?.Title == media?.Title ? browser.Cover : null),
                    MediaState.Browser => browser.Cover,
                    _ => null, // An iPhone does not send covers over Bluetooth.
                };
                hub.SetState("cover", cover);
                log.Write($"source: {shown ?? "none"}, cover: {(cover is null ? "no" : "yes")}, "
                    + $"from Windows: {(shown == MediaState.Pc ? covers.Outcome : "not asked")}, extension: {browser.Status}");
            } while (await timer.WaitForNextTickAsync(stop));
        }
        catch (OperationCanceledException) { }
    }

    private static async Task<Track?> ReadAsync()
    {
        try
        {
            var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            Track? paused = null;
            // The current one goes first: it wins when several are alike.
            foreach (var session in new[] { manager.GetCurrentSession() }.Concat(manager.GetSessions()))
            {
                if (session is null || await ReadAsync(session) is not { } track) continue;
                if (track.Media.Playing) return track;
                paused ??= track;
            }
            return paused;
        }
        catch (Exception)
        {
            // Windows reports a player closing mid-call in many ways; the next tick reads the new state.
            return null;
        }
    }

    /// <summary>Returns null for a session without a track. Chrome keeps one while Spotify there plays on another device.</summary>
    private static async Task<Track?> ReadAsync(GlobalSystemMediaTransportControlsSession session)
    {
        try
        {
            var track = await session.TryGetMediaPropertiesAsync();
            if (string.IsNullOrEmpty(track.Title) && string.IsNullOrEmpty(track.Artist)) return null;
            var timeline = session.GetTimelineProperties();
            var playing = session.GetPlaybackInfo().PlaybackStatus
                == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var timed = timeline.EndTime > TimeSpan.Zero;
            // Some players leave this at its zero, year 1601: counting from it would show every track as finished.
            var updated = timeline.LastUpdatedTime;
            return new Track(new MediaState(track.Title, track.Artist, playing,
                timed ? timeline.Position.TotalSeconds : null,
                timed ? timeline.EndTime.TotalSeconds : null,
                timed && updated > DateTimeOffset.UnixEpoch ? updated.ToUnixTimeMilliseconds() : null), track.Thumbnail);
        }
        catch (Exception)
        {
            // The player closed mid-call. Others may still be there.
            return null;
        }
    }
}
