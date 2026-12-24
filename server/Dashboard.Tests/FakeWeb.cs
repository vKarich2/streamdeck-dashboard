using System.Net;
using System.Text;
using Dashboard.Core;

namespace Dashboard.Tests;

/// <summary>Answers like Open-Meteo and Nominatim, and records what was asked.</summary>
internal sealed class FakeWeb : HttpMessageHandler
{
    public readonly List<string> Asked = [];
    public bool Down;
    public bool NamesDown;
    public string Now = "2026-12-24T15:45";

    public WeatherApi Api => new(new HttpClient(this));

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
    {
        var url = request.RequestUri!.AbsoluteUri;
        lock (Asked) Asked.Add(url);
        var names = request.RequestUri.Host.Contains("nominatim");
        if (Down || (names && NamesDown)) throw new HttpRequestException("offline");
        var json = names
            ? """{"address":{"town":"Зеленодольск","state":"Татарстан"}}"""
            : request.RequestUri.Host.StartsWith("geocoding")
                ? """{"results":[{"id":1,"name":"Казань","latitude":55.78874,"longitude":49.12214,"admin1":"Татарстан","country":"Россия"}]}"""
                : Forecast();
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        });
    }

    /// <summary>48 hours from midnight; the temperature falls by one degree an hour.</summary>
    private string Forecast()
    {
        var start = new DateTime(2026, 12, 24);
        var times = Enumerable.Range(0, 48).Select(h => $"\"{start.AddHours(h):yyyy-MM-dd'T'HH:mm}\"");
        var temps = Enumerable.Range(0, 48).Select(h => -h);
        return $$$"""
            {"current":{"time":"{{{Now}}}","interval":900,"temperature_2m":-3.4,"weather_code":73,"is_day":1},
             "hourly":{"time":[{{{string.Join(",", times)}}}],"temperature_2m":[{{{string.Join(",", temps)}}}]}}
            """;
    }
}

internal sealed class FakeLocator : ILocator
{
    public (double Lat, double Lon)? Here;
    public Task<(double Lat, double Lon)?> LocateAsync(CancellationToken stop) => Task.FromResult(Here);
}
