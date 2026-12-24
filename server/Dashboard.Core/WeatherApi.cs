using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dashboard.Core;

/// <summary>A place to show weather for. Region only helps to tell search results apart.</summary>
public sealed record City(string Name, double Lat, double Lon, string? Region = null);

public sealed record Forecast(double Temp, int Code, bool IsDay, double? NightTemp);

/// <summary>Open-Meteo for weather and city search, OpenStreetMap Nominatim for the name of a place.</summary>
public sealed class WeatherApi(HttpClient http)
{
    public static HttpClient CreateHttp()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("StreamdeckDashboard/0.1"); // Nominatim refuses anonymous clients
        return http;
    }

    public async Task<Forecast> ForecastAsync(double lat, double lon, CancellationToken stop)
    {
        var reply = await GetAsync<ForecastReply>("https://api.open-meteo.com/v1/forecast?" + Position("latitude", lat, "longitude", lon)
            + "&current=temperature_2m,weather_code,is_day&hourly=temperature_2m&timezone=auto&forecast_days=2", stop);
        var now = reply.Current;
        return new Forecast(now.Temperature, now.Code, now.IsDay == 1,
            NightTemp(DateTime.Parse(now.Time, CultureInfo.InvariantCulture), reply.Hourly));
    }

    /// <summary>The lowest temperature of the current night or, by day, of the coming one (21:00 to 6:59).</summary>
    private static double? NightTemp(DateTime now, Hourly hourly)
    {
        var thisHour = now.Date.AddHours(now.Hour);
        return hourly.Time.Zip(hourly.Temperature)
            .Select(h => (Time: DateTime.Parse(h.First, CultureInfo.InvariantCulture), Temp: h.Second))
            .SkipWhile(h => h.Time < thisHour || !IsNight(h.Time))
            .TakeWhile(h => IsNight(h.Time))
            .Min(h => h.Temp);
    }

    private static bool IsNight(DateTime time) => time.Hour is >= 21 or < 7;

    public async Task<City[]> SearchAsync(string name, CancellationToken stop)
    {
        var reply = await GetAsync<SearchReply>("https://geocoding-api.open-meteo.com/v1/search?count=6&language=ru&name="
            + Uri.EscapeDataString(name), stop);
        return [.. (reply.Results ?? []).Select(r => new City(r.Name, r.Latitude, r.Longitude,
            string.Join(", ", new[] { r.Admin1, r.Country }.Where(p => !string.IsNullOrEmpty(p) && p != r.Name))))];
    }

    /// <summary>The settlement at these coordinates, or null where there is none.</summary>
    public async Task<string?> NameAsync(double lat, double lon, CancellationToken stop)
    {
        var reply = await GetAsync<ReverseReply>("https://nominatim.openstreetmap.org/reverse?format=jsonv2&zoom=10&accept-language=ru&"
            + Position("lat", lat, "lon", lon), stop);
        return reply.Address is not { } a ? null
            : a.City ?? a.Town ?? a.Village ?? a.Municipality ?? a.County ?? a.State;
    }

    /// <summary>Two decimals, about a kilometre: enough for weather, and no exact address leaves the PC.</summary>
    private static string Position(string latName, double lat, string lonName, double lon) =>
        string.Create(CultureInfo.InvariantCulture, $"{latName}={lat:0.00}&{lonName}={lon:0.00}");

    private async Task<T> GetAsync<T>(string url, CancellationToken stop) where T : class =>
        await http.GetFromJsonAsync<T>(url, stop) ?? throw new JsonException("empty reply");

    private sealed record ForecastReply
    {
        public required Current Current { get; init; }
        public required Hourly Hourly { get; init; }
    }

    private sealed record Current
    {
        public required string Time { get; init; }
        [JsonPropertyName("temperature_2m")] public required double Temperature { get; init; }
        [JsonPropertyName("weather_code")] public required int Code { get; init; }
        [JsonPropertyName("is_day")] public required int IsDay { get; init; }
    }

    private sealed record Hourly
    {
        public required string[] Time { get; init; }
        [JsonPropertyName("temperature_2m")] public required double?[] Temperature { get; init; }
    }

    private sealed record SearchReply(SearchResult[]? Results);

    private sealed record SearchResult
    {
        public required string Name { get; init; }
        public required double Latitude { get; init; }
        public required double Longitude { get; init; }
        public string? Admin1 { get; init; }
        public string? Country { get; init; }
    }

    private sealed record ReverseReply(Address? Address);

    private sealed record Address(string? City, string? Town, string? Village, string? Municipality, string? County, string? State);
}
