using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace AnotherTest.Api.Features.WeeklyForecast;

// One use case: see the coming week's weather for Harestua. Clients load it over HTTP and keep it
// fresh over SignalR. The hub sends the forecast on connect, and the publisher pushes it on a timer.
public static class GetWeeklyForecast
{
    public const string HttpClientName = nameof(GetWeeklyForecast);
    public const string HubPath = "/hubs/weekly-forecast";
    public const string ForecastUpdatedMessage = "ForecastUpdated";
    public const string ForecastUnavailableMessage = "ForecastUnavailable";
    public const int DayCount = 7;

    // Harestua, Lunner. MET Norway rejects coordinates with more than four decimals.
    private const string ForecastPath = "weatherapi/locationforecast/2.0/compact?lat=60.1955&lon=10.7128";

    // The week spans daylight saving changes, so days are cut by Norwegian local time, not a fixed offset.
    private static readonly TimeZoneInfo _norway = TimeZoneInfo.FindSystemTimeZoneById("Europe/Oslo");

    public record Day(
        DateOnly Date,
        double MinTemperatureC,
        double MaxTemperatureC,
        double PrecipitationMm,
        string? SymbolCode);

    public record Response(string Location, DateTimeOffset UpdatedAt, IReadOnlyList<Day> Days);

    public record Forecasted(Response Forecast);
    public record ForecastUnavailable(string Reason);
    public union Result(Forecasted, ForecastUnavailable);

    public sealed class Settings
    {
        public TimeSpan RefreshInterval { get; init; } = TimeSpan.FromMinutes(10);
    }

    public static IServiceCollection AddGetWeeklyForecast(this IServiceCollection services)
    {
        services.AddOptions<Settings>().BindConfiguration("WeeklyForecast");
        services.AddSignalR();
        services.AddHostedService<Publisher>();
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

    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/weather-forecast/harestua/week", Handle).WithName(nameof(GetWeeklyForecast));
        app.MapHub<ForecastHub>(HubPath);
    }

    private static async Task<IResult> Handle(
        IHttpClientFactory httpClientFactory,
        TimeProvider timeProvider,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken) =>
        await ExecuteAsync(httpClientFactory, timeProvider, cancellationToken) switch
        {
            Forecasted f => Results.Ok(f.Forecast),
            ForecastUnavailable u => Unavailable(loggerFactory.CreateLogger(nameof(GetWeeklyForecast)), u),
        };

    private static IResult Unavailable(ILogger logger, ForecastUnavailable unavailable)
    {
        LogUnavailable(logger, unavailable);
        return Results.Problem("The weather forecast service is unavailable.", statusCode: StatusCodes.Status502BadGateway);
    }

    private static void LogUnavailable(ILogger logger, ForecastUnavailable unavailable) =>
        logger.LogWarning("Weekly weather forecast for Harestua unavailable: {Reason}", unavailable.Reason);

    // SignalR translation of the result, the counterpart of Handle for pushed updates.
    private static Task SendAsync(IClientProxy clients, Result result, ILogger logger, CancellationToken cancellationToken) =>
        result switch
        {
            Forecasted f => clients.SendAsync(ForecastUpdatedMessage, f.Forecast, cancellationToken),
            ForecastUnavailable u => SendUnavailableAsync(clients, u, logger, cancellationToken),
        };

    private static Task SendUnavailableAsync(
        IClientProxy clients,
        ForecastUnavailable unavailable,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        LogUnavailable(logger, unavailable);
        return clients.SendAsync(ForecastUnavailableMessage, "The weather forecast service is unavailable.", cancellationToken);
    }

    public sealed class ForecastHub(
        IHttpClientFactory httpClientFactory,
        TimeProvider timeProvider,
        ILogger<ForecastHub> logger) : Hub
    {
        public override async Task OnConnectedAsync()
        {
            var cancellationToken = Context.ConnectionAborted;
            var result = await ExecuteAsync(httpClientFactory, timeProvider, cancellationToken);
            await SendAsync(Clients.Caller, result, logger, cancellationToken);
        }
    }

    // Broadcasts the forecast to every connected client. The first push happens one interval after
    // start-up; clients that connect before then get the forecast from the hub.
    public sealed class Publisher(
        IHttpClientFactory httpClientFactory,
        TimeProvider timeProvider,
        IHubContext<ForecastHub> hubContext,
        IOptions<Settings> settings,
        ILogger<Publisher> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(settings.Value.RefreshInterval, timeProvider);
            try
            {
                while (await timer.WaitForNextTickAsync(stoppingToken))
                {
                    var result = await GetWeeklyForecast.ExecuteAsync(httpClientFactory, timeProvider, stoppingToken);
                    await SendAsync(hubContext.Clients.All, result, logger, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Normal shutdown.
            }
        }
    }

    private static async Task<Result> ExecuteAsync(
        IHttpClientFactory httpClientFactory,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        LocationForecast? forecast;
        try
        {
            forecast = await httpClientFactory.CreateClient(HttpClientName)
                .GetFromJsonAsync<LocationForecast>(ForecastPath, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            return new ForecastUnavailable(exception.Message);
        }
        catch (JsonException exception)
        {
            return new ForecastUnavailable(exception.Message);
        }

        if (forecast is null)
        {
            return new ForecastUnavailable("Empty forecast response.");
        }

        var now = timeProvider.GetUtcNow();
        var days = Summarize(forecast.Properties.Timeseries, DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, _norway).DateTime));
        return days.Count == 0
            ? new ForecastUnavailable("The forecast has no data for the coming week.")
            : new Forecasted(new Response("Harestua", now, days));
    }

    // MET's series is hourly for the first days and six-hourly after that. An hourly step carries its
    // own hour of precipitation; a six-hourly step has no next_1_hours and carries the next six hours.
    // Counting each step's shortest period therefore covers the series without overlap.
    private static IReadOnlyList<Day> Summarize(IReadOnlyList<TimeStep> timeseries, DateOnly today)
    {
        var lastDay = today.AddDays(DayCount - 1);
        return
        [
            .. timeseries
                .Select(step => (Step: step, Local: TimeZoneInfo.ConvertTime(step.Time, _norway)))
                .Select(entry => (entry.Step, entry.Local, Date: DateOnly.FromDateTime(entry.Local.DateTime)))
                .Where(entry => entry.Date >= today && entry.Date <= lastDay)
                .GroupBy(entry => entry.Date)
                .OrderBy(group => group.Key)
                .Select(group => new Day(
                    group.Key,
                    group.Min(entry => entry.Step.Data.Instant.Details.AirTemperature),
                    group.Max(entry => entry.Step.Data.Instant.Details.AirTemperature),
                    Math.Round(group.Sum(entry => Precipitation(entry.Step.Data)), 1),
                    group
                        .Select(entry => (entry.Local, Symbol: Symbol(entry.Step.Data)))
                        .Where(entry => entry.Symbol is not null)
                        // The symbol closest to midday best describes the day.
                        .OrderBy(entry => Math.Abs(entry.Local.Hour - 12))
                        .Select(entry => entry.Symbol)
                        .FirstOrDefault())),
        ];
    }

    private static double Precipitation(TimeStepData data) =>
        (data.Next1Hours ?? data.Next6Hours)?.Details?.PrecipitationAmount ?? 0;

    private static string? Symbol(TimeStepData data) =>
        data.Next6Hours?.Summary?.SymbolCode ?? data.Next1Hours?.Summary?.SymbolCode;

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
    private record Period(PeriodSummary? Summary, PeriodDetails? Details);
    private record PeriodSummary([property: JsonPropertyName("symbol_code")] string SymbolCode);
    private record PeriodDetails([property: JsonPropertyName("precipitation_amount")] double PrecipitationAmount);
}
