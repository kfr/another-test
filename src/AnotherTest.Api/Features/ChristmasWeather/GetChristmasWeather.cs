using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AnotherTest.Api.Features.ChristmasWeather;

public static class GetChristmasWeather
{
    public const string HttpClientName = nameof(GetChristmasWeather);

    // Harestua, Lunner. MET Norway rejects coordinates with more than four decimals.
    private const string ForecastPath = "weatherapi/locationforecast/2.0/compact?lat=60.1955&lon=10.7128";

    // Norwegian Christmas is celebrated on Christmas Eve. Norway is on CET (UTC+1) all of December.
    private static readonly DateOnly _christmasEve = new(2026, 12, 24);
    private static readonly DateTimeOffset _windowStart = new(2026, 12, 24, 0, 0, 0, TimeSpan.FromHours(1));
    private static readonly DateTimeOffset _windowEnd = _windowStart.AddDays(1);

    public record Response(
        DateOnly Date,
        string Location,
        double MinTemperatureC,
        double MaxTemperatureC,
        double PrecipitationMm,
        bool SnowExpected);

    public record Forecasted(Response Weather);
    public record NotForecastedYet(DateOnly Date);
    public record ForecastUnavailable(string Reason);
    public union Result(Forecasted, NotForecastedYet, ForecastUnavailable);

    public static IServiceCollection AddGetChristmasWeather(this IServiceCollection services)
    {
        services.AddHttpClient(HttpClientName, client =>
        {
            client.BaseAddress = new Uri("https://api.met.no/");
            // MET Norway's terms of service require an identifying User-Agent.
            client.DefaultRequestHeaders.UserAgent.Add(
                new ProductInfoHeaderValue("AnotherTest.Api", "1.0"));
            client.DefaultRequestHeaders.UserAgent.Add(
                new ProductInfoHeaderValue("(+https://github.com/kfr/another-test)"));
        });
        return services;
    }

    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/christmas-weather/harestua/2026", Handle).WithName(nameof(GetChristmasWeather));

    private static async Task<IResult> Handle(
        IHttpClientFactory httpClientFactory,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken) =>
        await ExecuteAsync(httpClientFactory.CreateClient(HttpClientName), cancellationToken) switch
        {
            Forecasted f => Results.Ok(f.Weather),
            NotForecastedYet n => Results.NotFound($"The forecast does not cover all of {n.Date:yyyy-MM-dd} yet."),
            ForecastUnavailable u => LogUnavailable(loggerFactory, u),
        };

    private static IResult LogUnavailable(ILoggerFactory loggerFactory, ForecastUnavailable unavailable)
    {
        loggerFactory.CreateLogger(nameof(GetChristmasWeather))
            .LogWarning("Weather forecast for Harestua unavailable: {Reason}", unavailable.Reason);
        return Results.Problem("The weather forecast service is unavailable.", statusCode: StatusCodes.Status502BadGateway);
    }

    private static async Task<Result> ExecuteAsync(HttpClient httpClient, CancellationToken cancellationToken)
    {
        LocationForecast? forecast;
        try
        {
            forecast = await httpClient.GetFromJsonAsync<LocationForecast>(ForecastPath, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            return new ForecastUnavailable(exception.Message);
        }
        catch (JsonException exception)
        {
            return new ForecastUnavailable(exception.Message);
        }

        return forecast is null
            ? new ForecastUnavailable("Empty forecast response.")
            : Summarize(forecast.Properties.Timeseries);
    }

    // Walks the forecast periods back to back from the start of Christmas Eve. The series is hourly
    // for the first days and six-hourly after that, so a period is one or six hours long.
    private static Result Summarize(IReadOnlyList<TimeStep> timeseries)
    {
        var cursor = _windowStart;
        var temperatures = new List<double>();
        var precipitation = 0.0;
        var snowExpected = false;

        foreach (var step in timeseries.OrderBy(s => s.Time))
        {
            if (step.Time != cursor)
            {
                continue;
            }

            var (length, amount) = (step.Data.Next1Hours, step.Data.Next6Hours) switch
            {
                ({ } hour, _) => (TimeSpan.FromHours(1), hour.Details.PrecipitationAmount),
                (null, { } sixHours) when cursor.AddHours(6) <= _windowEnd =>
                    (TimeSpan.FromHours(6), sixHours.Details.PrecipitationAmount),
                (null, _) => (TimeSpan.Zero, 0.0),
            };

            if (length == TimeSpan.Zero)
            {
                break;
            }

            var temperature = step.Data.Instant.Details.AirTemperature;
            temperatures.Add(temperature);
            precipitation += amount;
            snowExpected |= amount > 0 && temperature <= 0;
            cursor += length;

            if (cursor == _windowEnd)
            {
                return new Forecasted(new Response(
                    _christmasEve,
                    "Harestua",
                    temperatures.Min(),
                    temperatures.Max(),
                    Math.Round(precipitation, 1),
                    snowExpected));
            }
        }

        return new NotForecastedYet(_christmasEve);
    }

    // The subset of MET Norway's locationforecast "compact" format that this slice reads.
    private record LocationForecast(ForecastProperties Properties);
    private record ForecastProperties(IReadOnlyList<TimeStep> Timeseries);
    private record TimeStep(DateTimeOffset Time, TimeStepData Data);
    private record TimeStepData(
        Instant Instant,
        [property: JsonPropertyName("next_1_hours")] Period? Next1Hours,
        [property: JsonPropertyName("next_6_hours")] Period? Next6Hours);
    private record Instant(InstantDetails Details);
    private record InstantDetails([property: JsonPropertyName("air_temperature")] double AirTemperature);
    private record Period(PeriodDetails Details);
    private record PeriodDetails([property: JsonPropertyName("precipitation_amount")] double PrecipitationAmount);
}
