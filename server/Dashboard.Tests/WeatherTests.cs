using System.Globalization;
using System.Threading.Channels;
using Dashboard.Core;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dashboard.Tests;

public sealed class WeatherTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly FakeWeb _web = new();
    private readonly FakeLocator _locator = new() { Here = new Place(55.8467, 48.5012, Rough: false) };
    private readonly CancellationTokenSource _stop = new(TimeSpan.FromSeconds(20));
    private readonly Channel<WeatherState> _published = Channel.CreateUnbounded<WeatherState>();

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
        _folder.Dispose();
    }

    private WeatherService Start()
    {
        var service = new WeatherService(_folder.Path, _web.Api, _locator);
        _ = service.RunAsync(s => _published.Writer.TryWrite(s), NullLogger.Instance, _stop.Token);
        return service;
    }

    private ValueTask<WeatherState> NextAsync() => _published.Reader.ReadAsync(_stop.Token);

    [Fact]
    public async Task Follows_the_location_until_a_city_is_chosen_and_remembers_the_choice()
    {
        var service = Start();
        Assert.Equal(new WeatherState(-3.4, "Снег", -30, "snow", "Зеленодольск", true), await NextAsync());

        service.Choose(new City("Казань", 55.78874, 49.12214));
        Assert.Equal(new WeatherState(-3.4, "Снег", -30, "snow", "Казань", false), await NextAsync());

        Start();
        Assert.Equal("Казань", (await NextAsync()).City);

        service.Choose(null);
        Assert.True((await NextAsync()).Auto);
        Assert.Single(_web.Asked, url => url.Contains("nominatim")); // the place did not change
    }

    [Fact]
    public async Task Unknown_location_asks_to_choose_a_city()
    {
        _locator.Here = null;
        Start();
        Assert.Equal(new WeatherState(null, "Выбери город", null, null, null, true), await NextAsync());
        Assert.Empty(_web.Asked);
    }

    [Fact]
    public async Task Rough_location_is_marked_until_a_city_is_chosen()
    {
        _locator.Here = new Place(55.8467, 48.5012, Rough: true);
        var service = Start();
        Assert.True((await NextAsync()).Rough);
        service.Choose(new City("Казань", 55.78874, 49.12214));
        Assert.False((await NextAsync()).Rough);
    }

    [Fact]
    public async Task No_internet_shows_no_numbers()
    {
        _web.Down = true;
        Start();
        Assert.Equal(new WeatherState(null, "Прогноз недоступен", null, null, null, true), await NextAsync());
    }

    [Fact]
    public async Task Weather_works_without_the_name_of_the_place()
    {
        _web.NamesDown = true;
        Start();
        var state = await NextAsync();
        Assert.Equal(-3.4, state.Temp);
        Assert.Null(state.City);
    }

    [Theory]
    [InlineData("2026-12-24T15:45", -30)] // coming night: 21:00 to 6:59 tomorrow
    [InlineData("2026-12-24T03:15", -6)] // the rest of this night
    [InlineData("2026-12-24T23:30", -30)]
    public async Task Night_temperature_is_for_the_current_or_coming_night(string now, double expected)
    {
        _web.Now = now;
        Assert.Equal(expected, (await _web.Api.ForecastAsync(1, 2, default)).NightTemp);
    }

    [Fact]
    public async Task Coordinates_are_rounded_and_use_a_dot_on_russian_windows()
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
        try { await _web.Api.ForecastAsync(55.84671, -48.50129, default); }
        finally { CultureInfo.CurrentCulture = before; }
        Assert.Contains("latitude=55.85&longitude=-48.50&", _web.Asked.Single());
    }

    /// <summary>Checks the real services. Runs only when asked: they may be down or out of reach.</summary>
    [Fact]
    public async Task Live_services_still_answer_as_expected()
    {
        if (Environment.GetEnvironmentVariable("DASHBOARD_LIVE") != "1") return;
        var api = new WeatherApi(WeatherApi.CreateHttp());
        var city = (await api.SearchAsync("Казань", _stop.Token))[0];
        Assert.Equal("Казань", city.Name);
        Assert.NotNull((await api.ForecastAsync(city.Lat, city.Lon, _stop.Token)).NightTemp);
        Assert.Equal("Казань", await api.NameAsync(city.Lat, city.Lon, _stop.Token));
        Assert.Empty(await api.SearchAsync("ъъъъъъъъ", _stop.Token));
    }
}
