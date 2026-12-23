using System.Globalization;
using System.Net;
using System.Text;
using System.Threading.Channels;
using AnotherTest.Api.Features.WeeklyForecast;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace AnotherTest.Api.Tests.Features.WeeklyForecast;

public sealed class GetWeeklyForecastTests
{
    private const string Route = "/weather-forecast/harestua/week";

    // 11:00 in Norway on 23 December.
    private static readonly DateTimeOffset _now = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);

    // Midnight in Norway (UTC+1) on 23 December.
    private static readonly DateTimeOffset _todayStart = new(2026, 12, 22, 23, 0, 0, TimeSpan.Zero);

    private static readonly Day[] _expectedDays =
    [
        new(new DateOnly(2026, 12, 23), -10, 13, 2.4, "snow"),
        new(new DateOnly(2026, 12, 24), 14, 37, 2.4, "snow"),
        .. Enumerable.Range(25, 5).Select(day => new Day(new DateOnly(2026, 12, day), -3, 0, 4, "clearsky_day")),
    ];

    private record Day(DateOnly Date, double MinTemperatureC, double MaxTemperatureC, double PrecipitationMm, string? SymbolCode);

    private record Forecast(string Location, DateTimeOffset UpdatedAt, IReadOnlyList<Day> Days);

    [Fact]
    public async Task SummarizesTheComingSevenDaysInNorwegianTime()
    {
        using var factory = CreateFactory(new FakeTimeProvider(_now), HttpStatusCode.OK, WeekForecast());
        using var client = factory.CreateClient();

        var forecast = await client.GetFromJsonAsync<Forecast>(Route);

        Assert.NotNull(forecast);
        Assert.Equal("Harestua", forecast.Location);
        Assert.Equal(_now, forecast.UpdatedAt);
        Assert.Equal(_expectedDays, forecast.Days);
    }

    [Fact]
    public async Task ReturnsBadGatewayWhenForecastServiceFails()
    {
        using var factory = CreateFactory(new FakeTimeProvider(_now), HttpStatusCode.InternalServerError, "");
        using var client = factory.CreateClient();

        var response = await client.GetAsync(Route);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    [Fact]
    public async Task HubSendsForecastOnConnectAndOnEveryRefresh()
    {
        var time = new FakeTimeProvider(_now);
        using var factory = CreateFactory(time, HttpStatusCode.OK, WeekForecast());
        var updates = Channel.CreateUnbounded<Forecast>();
        await using var connection = Connect(factory);
        connection.On<Forecast>(GetWeeklyForecast.ForecastUpdatedMessage, forecast => updates.Writer.TryWrite(forecast));

        await connection.StartAsync(CancellationToken.None);
        var onConnect = await ReadAsync(updates);
        time.Advance(TimeSpan.FromMinutes(10));
        var onRefresh = await ReadAsync(updates);

        Assert.Equal(_expectedDays, onConnect.Days);
        Assert.Equal(_now, onConnect.UpdatedAt);
        Assert.Equal(_expectedDays, onRefresh.Days);
        Assert.Equal(_now.AddMinutes(10), onRefresh.UpdatedAt);
    }

    [Fact]
    public async Task HubReportsWhenForecastServiceFails()
    {
        using var factory = CreateFactory(new FakeTimeProvider(_now), HttpStatusCode.InternalServerError, "");
        var messages = Channel.CreateUnbounded<string>();
        await using var connection = Connect(factory);
        connection.On<string>(GetWeeklyForecast.ForecastUnavailableMessage, message => messages.Writer.TryWrite(message));

        await connection.StartAsync(CancellationToken.None);

        Assert.Equal("The weather forecast service is unavailable.", await ReadAsync(messages));
    }

    private static async Task<T> ReadAsync<T>(Channel<T> channel) =>
        await channel.Reader.ReadAsync(CancellationToken.None).AsTask().WaitAsync(TimeSpan.FromSeconds(10));

    private static HubConnection Connect(WebApplicationFactory<Program> factory)
    {
        var server = factory.Server;
        return new HubConnectionBuilder()
            .WithUrl(new Uri(server.BaseAddress, GetWeeklyForecast.HubPath), options =>
            {
                options.HttpMessageHandlerFactory = _ => server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
            })
            .Build();
    }

    private static WebApplicationFactory<Program> CreateFactory(TimeProvider time, HttpStatusCode status, string body) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.AddSingleton(time);
                services.AddHttpClient(GetWeeklyForecast.HttpClientName)
                    .ConfigurePrimaryHttpMessageHandler(() => new StubHandler(status, body));
            }));

    // Mirrors MET's shape: hourly steps for two days, then six-hourly steps for a week more.
    private static string WeekForecast()
    {
        string[] steps =
        [
            HourlyStep(_todayStart.AddHours(-1), temperature: -50, precipitation: 50, symbol: "rain"),
            .. Enumerable.Range(0, 48).Select(hour => HourlyStep(
                _todayStart.AddHours(hour),
                temperature: hour - 10,
                precipitation: 0.1,
                symbol: hour % 24 == 12 ? "snow" : "cloudy")),
            .. Enumerable.Range(0, 7 * 4).Select(period => SixHourlyStep(
                _todayStart.AddHours(48 + (period * 6)),
                temperature: -(period % 4),
                precipitation: 1,
                symbol: period % 4 == 2 ? "clearsky_day" : "fog")),
        ];
        return $$"""{"type": "Feature", "properties": { "timeseries": [{{string.Join(",", steps)}}] } }""";
    }

    private static string HourlyStep(DateTimeOffset time, double temperature, double precipitation, string symbol) =>
        $$"""
        { "time": "{{time.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}}", "data": {
          "instant": { "details": { "air_temperature": {{Number(temperature)}} } },
          "next_1_hours": { "summary": { "symbol_code": "ignored" }, "details": { "precipitation_amount": {{Number(precipitation)}} } },
          "next_6_hours": { "summary": { "symbol_code": "{{symbol}}" }, "details": { "precipitation_amount": 99 } } } }
        """;

    private static string SixHourlyStep(DateTimeOffset time, double temperature, double precipitation, string symbol) =>
        $$"""
        { "time": "{{time.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}}", "data": {
          "instant": { "details": { "air_temperature": {{Number(temperature)}} } },
          "next_6_hours": { "summary": { "symbol_code": "{{symbol}}" }, "details": { "precipitation_amount": {{Number(precipitation)}} } } } }
        """;

    private static string Number(double value) => value.ToString(CultureInfo.InvariantCulture);

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            });
    }
}
