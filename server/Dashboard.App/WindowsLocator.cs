using Dashboard.Core;
using Windows.Devices.Geolocation;

namespace Dashboard.App;

/// <summary>The location service built into Windows. Create it on the UI thread: Windows may ask for consent.</summary>
internal sealed class WindowsLocator : ILocator
{
    private const double RoughMeters = 10_000;

    private readonly Task _asked = AskAsync();

    private static async Task AskAsync()
    {
        try { await Geolocator.RequestAccessAsync(); }
        catch (Exception) { } // LocateAsync finds out for itself whether access was given
    }

    public async Task<Place?> LocateAsync(CancellationToken stop)
    {
        await _asked.WaitAsync(stop);
        try
        {
            // High accuracy, so that Windows does not settle for the IP address when it can look at Wi-Fi around.
            var locator = new Geolocator { DesiredAccuracy = PositionAccuracy.High };
            var found = await locator.GetGeopositionAsync(TimeSpan.FromMinutes(10), TimeSpan.FromSeconds(30)).AsTask(stop);
            var point = found.Coordinate.Point.Position;
            // The IP address of a phone hotspot belongs to the carrier and can point hundreds of kilometres away.
            var rough = found.Coordinate.PositionSource == PositionSource.IPAddress || found.Coordinate.Accuracy > RoughMeters;
            return new Place(point.Latitude, point.Longitude, rough);
        }
        catch (Exception) when (!stop.IsCancellationRequested)
        {
            // Turned off, denied or timed out: Windows has a different exception for each, the panel needs none of them.
            return null;
        }
    }
}
