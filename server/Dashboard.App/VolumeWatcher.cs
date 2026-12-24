using Dashboard.Core;

namespace Dashboard.App;

/// <summary>Publishes the PC's volume, whoever changed it: the panel, the keyboard or Windows.</summary>
internal static class VolumeWatcher
{
    // shortcut: polls, switch to RegisterControlChangeNotify if the delay is ever noticeable.
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(250);

    public static async Task RunAsync(PanelHub hub, CancellationToken stop)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            do
            {
                hub.SetState("volume", Read());
            } while (await timer.WaitForNextTickAsync(stop));
        }
        catch (OperationCanceledException) { }
    }

    private static VolumeState? Read()
    {
        try
        {
            return SystemVolume.Read();
        }
        catch (Exception)
        {
            // Windows reports a device vanishing between two calls in many ways; the next tick reads the new one.
            return null;
        }
    }
}
