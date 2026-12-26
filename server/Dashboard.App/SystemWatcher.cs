using Dashboard.Core;

namespace Dashboard.App;

/// <summary>Publishes the load of this PC and its last 10 minutes.</summary>
internal static class SystemWatcher
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    public static async Task RunAsync(PanelHub hub, CancellationToken stop)
    {
        using var reader = new SystemReader();
        var history = new SystemHistory();
        using var timer = new PeriodicTimer(Interval);
        try
        {
            do
            {
                var state = reader.Read();
                hub.SetState("system", state);
                hub.SetState("history", history.Add(state, DateTimeOffset.UtcNow));
            } while (await timer.WaitForNextTickAsync(stop));
        }
        catch (OperationCanceledException) { }
    }
}
