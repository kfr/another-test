using System.Globalization;
using System.Net;
using System.Text;
using AnotherTest.Api.Features.ChristmasWeather;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace AnotherTest.Api.Tests.Features.ChristmasWeather;

public sealed class GetChristmasWeatherTests
{
    private const string Route = "/christmas-weather/harestua/2026";

    private record Weather(
        DateOnly Date,
        string Location,
        double MinTemperatureC,
        double MaxTemperatureC,
        double PrecipitationMm,
        bool SnowExpected);

    [Fact]
    public async Task SummarizesHourlyForecastForChristmasEve()
    {
        // Hourly steps from 23:00 UTC on 23 December (midnight in Norway) through Christmas Eve.
        var start = new DateTimeOffset(2026, 12, 23, 23, 0, 0, TimeSpan.Zero);
        var steps = Enumerable.Range(-2, 30)
            .Select(hour => HourlyStep(start.AddHours(hour), temperature: hour - 10, precipitation: hour == 3 ? 0.4 : 0.1));
        using var factory = CreateFactory(HttpStatusCode.OK, Forecast(steps));
        using var client = factory.CreateClient();

        var weather = await client.GetFromJsonAsync<Weather>(Route);

        Assert.Equal(
            new Weather(new DateOnly(2026, 12, 24), "Harestua", -10, 13, 2.7, SnowExpected: true),
            weather);
    }

    [Fact]
    public async Task CombinesHourlyAndSixHourlySteps()
    {
        var start = new DateTimeOffset(2026, 12, 23, 23, 0, 0, TimeSpan.Zero);
        string[] steps =
        [
            .. Enumerable.Range(0, 6).Select(hour => HourlyStep(start.AddHours(hour), temperature: 2, precipitation: 0.5)),
            SixHourlyStep(start.AddHours(6), temperature: 3, precipitation: 1),
            SixHourlyStep(start.AddHours(12), temperature: 4, precipitation: 2),
            SixHourlyStep(start.AddHours(18), temperature: 1, precipitation: 0),
            SixHourlyStep(start.AddHours(24), temperature: 0, precipitation: 9),
        ];
        using var factory = CreateFactory(HttpStatusCode.OK, Forecast(steps));
        using var client = factory.CreateClient();

        var weather = await client.GetFromJsonAsync<Weather>(Route);

        Assert.Equal(
            new Weather(new DateOnly(2026, 12, 24), "Harestua", 1, 4, 6, SnowExpected: false),
            weather);
    }

    [Fact]
    public async Task ReturnsNotFoundWhenForecastDoesNotCoverChristmasEve()
    {
        var start = new DateTimeOffset(2026, 12, 23, 23, 0, 0, TimeSpan.Zero);
        var steps = Enumerable.Range(0, 12).Select(hour => HourlyStep(start.AddHours(hour), temperature: 0, precipitation: 0));
        using var factory = CreateFactory(HttpStatusCode.OK, Forecast(steps));
        using var client = factory.CreateClient();

        var response = await client.GetAsync(Route);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ReturnsBadGatewayWhenForecastServiceFails()
    {
        using var factory = CreateFactory(HttpStatusCode.InternalServerError, "");
        using var client = factory.CreateClient();

        var response = await client.GetAsync(Route);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    private static WebApplicationFactory<Program> CreateFactory(HttpStatusCode status, string body) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
                services.AddHttpClient(GetChristmasWeather.HttpClientName)
                    .ConfigurePrimaryHttpMessageHandler(() => new StubHandler(status, body))));

    private static string Forecast(IEnumerable<string> steps) =>
        $$"""{"type": "Feature", "properties": { "timeseries": [{{string.Join(",", steps)}}] } }""";

    private static string HourlyStep(DateTimeOffset time, double temperature, double precipitation) =>
        $$"""
        { "time": "{{time:yyyy-MM-ddTHH:mm:ssZ}}", "data": {
          "instant": { "details": { "air_temperature": {{Number(temperature)}} } },
          "next_1_hours": { "details": { "precipitation_amount": {{Number(precipitation)}} } },
          "next_6_hours": { "details": { "precipitation_amount": 99 } } } }
        """;

    private static string SixHourlyStep(DateTimeOffset time, double temperature, double precipitation) =>
        $$"""
        { "time": "{{time:yyyy-MM-ddTHH:mm:ssZ}}", "data": {
          "instant": { "details": { "air_temperature": {{Number(temperature)}} } },
          "next_6_hours": { "details": { "precipitation_amount": {{Number(precipitation)}} } } } }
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
