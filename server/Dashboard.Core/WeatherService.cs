using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Dashboard.Core;

/// <summary>Finds out where this PC is.</summary>
public interface ILocator
{
    /// <summary>Returns null when the system does not know or does not tell.</summary>
    Task<(double Lat, double Lon)?> LocateAsync(CancellationToken stop);
}

/// <summary>The "weather" topic. Without a Temp, Text says what is wrong.</summary>
public sealed record WeatherState(double? Temp, string Text, double? NightTemp, string? Icon, string? City, bool Auto);

/// <summary>Keeps the weather fresh for the chosen city or, if none is chosen, for where the PC is.</summary>
public sealed class WeatherService
{
    private static readonly TimeSpan Refresh = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan Retry = TimeSpan.FromMinutes(1);

    private readonly Lock _gate = new();
    private readonly string _path;
    private readonly WeatherApi _api;
    private readonly ILocator _locator;
    private City? _chosen;
    private CancellationTokenSource? _wake;
    private City? _lastFound;

    public WeatherService(string folder, WeatherApi api, ILocator locator)
    {
        (_path, _api, _locator) = (Path.Combine(folder, "city.json"), api, locator);
        _chosen = DataFile.Read<City>(_path, "Удали его и выбери город на панели заново.");
    }

    public Task<City[]> SearchAsync(string name, CancellationToken stop) => _api.SearchAsync(name, stop);

    /// <summary>Remembers the city and updates the weather at once. Null means "follow the PC's location".</summary>
    public void Choose(City? city)
    {
        lock (_gate)
        {
            if (city is null) File.Delete(_path);
            else DataFile.Write(_path, city);
            _chosen = city;
            _wake?.CancelAsync();
        }
    }

    public async Task RunAsync(Action<WeatherState> publish, ILogger log, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            using var wake = CancellationTokenSource.CreateLinkedTokenSource(stop);
            City? chosen;
            lock (_gate) (_wake, chosen) = (wake, _chosen);
            try
            {
                var state = await ReadAsync(chosen, log, wake.Token);
                publish(state);
                await Task.Delay(state.Temp is null ? Retry : Refresh, wake.Token);
            }
            catch (OperationCanceledException) { } // another city was chosen, or the program is closing
            finally
            {
                lock (_gate) _wake = null;
            }
        }
    }

    private async Task<WeatherState> ReadAsync(City? chosen, ILogger log, CancellationToken stop)
    {
        var auto = chosen is null;
        var city = chosen;
        try
        {
            city ??= await FindAsync(log, stop);
            if (city is null) return new(null, "Выбери город", null, null, null, auto);
            var forecast = await _api.ForecastAsync(city.Lat, city.Lon, stop);
            var (text, icon) = Describe(forecast.Code, forecast.IsDay);
            return new(forecast.Temp, text, forecast.NightTemp, icon, NameOf(city), auto);
        }
        catch (Exception e) when (IsServiceFailure(e, stop))
        {
            log.LogWarning("Weather is unavailable: {Reason}", e.Message);
            return new(null, "Прогноз недоступен", null, null, city is null ? null : NameOf(city), auto);
        }
    }

    private static string? NameOf(City city) => city.Name.Length > 0 ? city.Name : null;

    /// <summary>Where the PC is. A place without a known name gets an empty one and still has weather.</summary>
    private async Task<City?> FindAsync(ILogger log, CancellationToken stop)
    {
        if (await _locator.LocateAsync(stop) is not var (lat, lon)) return null;
        // Asking for the name again only after a move of some 5 km keeps to Nominatim's usage policy.
        if (_lastFound is { } last && Math.Abs(last.Lat - lat) < 0.05 && Math.Abs(last.Lon - lon) < 0.05) return last;
        try
        {
            var name = await _api.NameAsync(lat, lon, stop);
            return _lastFound = new City(name ?? "", lat, lon);
        }
        catch (Exception e) when (IsServiceFailure(e, stop))
        {
            log.LogWarning("City name is unavailable: {Reason}", e.Message);
            return new City("", lat, lon);
        }
    }

    /// <summary>No network, a timeout or a reply in an unexpected form, but not our own cancellation.</summary>
    internal static bool IsServiceFailure(Exception e, CancellationToken stop) =>
        e is HttpRequestException or JsonException or FormatException
        || (e is OperationCanceledException && !stop.IsCancellationRequested);

    /// <summary>WMO weather codes as listed by Open-Meteo. Texts are short: the card is small.</summary>
    internal static (string Text, string Icon) Describe(int code, bool day) => code switch
    {
        0 => ("Ясно", day ? "sun" : "moon"),
        1 or 2 => ("Малооблачно", day ? "cloud-sun" : "cloud-moon"),
        3 => ("Пасмурно", "cloud"),
        45 or 48 => ("Туман", "fog"),
        51 or 53 or 55 => ("Морось", "rain"),
        56 or 57 or 66 or 67 => ("Гололёд", "rain"),
        61 or 63 or 80 or 81 => ("Дождь", "rain"),
        65 or 82 => ("Ливень", "rain"),
        71 or 73 or 77 or 85 => ("Снег", "snow"),
        75 or 86 => ("Снегопад", "snow"),
        95 or 97 => ("Гроза", "storm"),
        96 or 99 => ("Гроза, град", "storm"),
        _ => ("Без описания", "cloud"),
    };
}
