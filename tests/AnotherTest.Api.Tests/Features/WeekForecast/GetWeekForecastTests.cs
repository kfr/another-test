using System.Collections.Concurrent;
using System.Net;
using System.Text;
using AnotherTest.Api.Features.WeekForecast;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace AnotherTest.Api.Tests.Features.WeekForecast;

public sealed class GetWeekForecastTests
{
    private const string Route = "/week-forecast";

    // 21:00 in Norway on 23 December, so "today" is the 23rd and the week runs through the 29th.
    private static readonly DateTimeOffset _now = new(2026, 12, 23, 20, 0, 0, TimeSpan.Zero);

    private record Day(DateOnly Date, double MinTemperatureC, double MaxTemperatureC, double PrecipitationMm, string? SymbolCode);
    private record Forecast(string Location, DateTimeOffset UpdatedAt, Day[] Days);

    private static readonly string _forecast = $$"""
        {"type": "Feature", "properties": { "timeseries": [
          { "time": "2026-12-23T22:00:00Z", "data": {
            "instant": { "details": { "air_temperature": -5 } },
            "next_1_hours": { "summary": { "symbol_code": "snow" }, "details": { "precipitation_amount": 0.2 } },
            "next_6_hours": { "summary": { "symbol_code": "snow" }, "details": { "precipitation_amount": 99 } } } },
          { "time": "2026-12-23T23:00:00Z", "data": {
            "instant": { "details": { "air_temperature": -3 } },
            "next_1_hours": { "summary": { "symbol_code": "cloudy" }, "details": { "precipitation_amount": 0.3 } },
            "next_6_hours": { "summary": { "symbol_code": "cloudy" }, "details": { "precipitation_amount": 99 } } } },
          { "time": "2026-12-24T11:00:00Z", "data": {
            "instant": { "details": { "air_temperature": 1 } },
            "next_6_hours": { "summary": { "symbol_code": "partlycloudy_day" }, "details": { "precipitation_amount": 1 } } } },
          { "time": "2026-12-29T11:00:00Z", "data": {
            "instant": { "details": { "air_temperature": 4 } },
            "next_6_hours": { "summary": { "symbol_code": "clearsky_day" }, "details": { "precipitation_amount": 0 } } } },
          { "time": "2026-12-29T23:00:00Z", "data": {
            "instant": { "details": { "air_temperature": 10 } },
            "next_6_hours": { "summary": { "symbol_code": "rain" }, "details": { "precipitation_amount": 5 } } } }
        ] } }
        """;

    private static readonly Day[] _expectedDays =
    [
        new(new DateOnly(2026, 12, 23), -5, -5, 0.2, "snow"),
        new(new DateOnly(2026, 12, 24), -3, 1, 1.3, "partlycloudy_day"),
        new(new DateOnly(2026, 12, 29), 4, 4, 0, "clearsky_day"),
    ];

    [Fact]
    public async Task SummarizesTheComingWeekPerNorwegianDay()
    {
        var requests = new ConcurrentQueue<Uri>();
        using var factory = CreateFactory(HttpStatusCode.OK, _forecast, requests);
        using var client = factory.CreateClient();

        var forecast = await client.GetFromJsonAsync<Forecast>(Route);

        Assert.NotNull(forecast);
        Assert.Equal("Harestua", forecast.Location);
        Assert.Equal(_now, forecast.UpdatedAt);
        Assert.Equal(_expectedDays, forecast.Days);
        Assert.Contains(requests, uri => uri.Query == "?lat=60.1955&lon=10.7128");
    }

    [Fact]
    public async Task ForecastsTheRequestedPlace()
    {
        var requests = new ConcurrentQueue<Uri>();
        using var factory = CreateFactory(HttpStatusCode.OK, _forecast, requests);
        using var client = factory.CreateClient();

        var forecast = await client.GetFromJsonAsync<Forecast>($"{Route}?name=Bergen&latitude=60.391263&longitude=5.322054");

        Assert.NotNull(forecast);
        Assert.Equal("Bergen", forecast.Location);
        Assert.Equal(_expectedDays, forecast.Days);
        // MET Norway rejects coordinates with more than four decimals.
        Assert.Contains(requests, uri => uri.Query == "?lat=60.3913&lon=5.3221");
    }

    [Theory]
    [InlineData("?name=Bergen&latitude=91&longitude=5")]
    [InlineData("?name=Bergen&latitude=60&longitude=-181")]
    [InlineData("?name=Bergen&latitude=north&longitude=5")]
    [InlineData("?name=Bergen&latitude=60")]
    [InlineData("?name=%20&latitude=60&longitude=5")]
    [InlineData("?latitude=60&longitude=5")]
    public async Task RejectsAnInvalidPlace(string query)
    {
        using var factory = CreateFactory(HttpStatusCode.OK, _forecast);
        using var client = factory.CreateClient();

        var response = await client.GetAsync(Route + query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ReturnsBadGatewayWhenForecastServiceFails()
    {
        using var factory = CreateFactory(HttpStatusCode.InternalServerError, "");
        using var client = factory.CreateClient();

        var response = await client.GetAsync(Route);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    [Fact]
    public async Task SendsForecastToClientsWhenTheyConnect()
    {
        using var factory = CreateFactory(HttpStatusCode.OK, _forecast);

        var forecast = await ReceiveForecastAsync(factory, GetWeekForecast.HubPath);

        Assert.Equal("Harestua", forecast.Location);
        Assert.Equal(_expectedDays, forecast.Days);
    }

    [Fact]
    public async Task SendsTheRequestedPlaceToClientsWhenTheyConnect()
    {
        var requests = new ConcurrentQueue<Uri>();
        using var factory = CreateFactory(HttpStatusCode.OK, _forecast, requests);

        var forecast = await ReceiveForecastAsync(
            factory, $"{GetWeekForecast.HubPath}?name=Troms%C3%B8&latitude=69.6489&longitude=18.9551");

        Assert.Equal("Tromsø", forecast.Location);
        Assert.Contains(requests, uri => uri.Query == "?lat=69.6489&lon=18.9551");
    }

    private static async Task<Forecast> ReceiveForecastAsync(WebApplicationFactory<Program> factory, string path)
    {
        var received = new TaskCompletionSource<Forecast>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, path), options =>
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler())
            .Build();
        connection.On<Forecast>(GetWeekForecast.ForecastUpdatedMessage, received.SetResult);

        await connection.StartAsync();
        return await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    private static WebApplicationFactory<Program> CreateFactory(
        HttpStatusCode status, string body, ConcurrentQueue<Uri>? requests = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<TimeProvider>(new FixedTimeProvider(_now));
                services.AddHttpClient(GetWeekForecast.HttpClientName)
                    .ConfigurePrimaryHttpMessageHandler(() => new StubHandler(status, body, requests ?? new()));
            }));

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class StubHandler(HttpStatusCode status, string body, ConcurrentQueue<Uri> requests) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri is { } uri)
            {
                requests.Enqueue(uri);
            }

            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            });
        }
    }
}
