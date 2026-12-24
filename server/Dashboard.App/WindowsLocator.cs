using Dashboard.Core;
using Windows.Devices.Geolocation;

namespace Dashboard.App;

/// <summary>The location service built into Windows. Create it on the UI thread: Windows may ask for consent.</summary>
internal sealed class WindowsLocator : ILocator
{
    private readonly Task _asked = AskAsync();

    private static async Task AskAsync()
    {
        try { await Geolocator.RequestAccessAsync(); }
        catch (Exception) { } // LocateAsync finds out for itself whether access was given
    }

    public async Task<(double Lat, double Lon)?> LocateAsync(CancellationToken stop)
    {
        await _asked.WaitAsync(stop);
        try
        {
            // A city is all that is needed, so a rough and slightly old position will do.
            var locator = new Geolocator { DesiredAccuracyInMeters = 3000 };
            var found = await locator.GetGeopositionAsync(TimeSpan.FromMinutes(10), TimeSpan.FromSeconds(30)).AsTask(stop);
            var point = found.Coordinate.Point.Position;
            return (point.Latitude, point.Longitude);
        }
        catch (Exception) when (!stop.IsCancellationRequested)
        {
            // Turned off, denied or timed out: Windows has a different exception for each, the panel needs none of them.
            return null;
        }
    }
}
