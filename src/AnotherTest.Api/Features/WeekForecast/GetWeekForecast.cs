using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace AnotherTest.Api.Features.WeekForecast;

public static class GetWeekForecast
{
    public const string HttpClientName = nameof(GetWeekForecast);
    public const string HubPath = "/hubs/week-forecast";
    public const string ForecastUpdatedMessage = "ForecastUpdated";

    private const int DayCount = 7;
    private const int MaxNameLength = 100;

    // Shown when the client does not ask for a place.
    private static readonly Location _harestua = new("Harestua", 60.1955, 10.7128);

    private static readonly TimeZoneInfo _norway = TimeZoneInfo.FindSystemTimeZoneById("Europe/Oslo");

    // One forecast step. PrecipitationMm and SymbolCode cover the PeriodHours (1 or 6) that start at Time.
    public record Hour(
        DateTimeOffset Time,
        double TemperatureC,
        double PrecipitationMm,
        int PeriodHours,
        double WindSpeedMps,
        double WindFromDirectionDegrees,
        string? SymbolCode);

    public record Day(
        DateOnly Date,
        double MinTemperatureC,
        double MaxTemperatureC,
        double PrecipitationMm,
        string? SymbolCode,
        IReadOnlyList<Hour> Hours);

    public record Response(string Location, DateTimeOffset UpdatedAt, IReadOnlyList<Day> Days);

    public record Forecasted(Response Forecast);
    public record ForecastUnavailable(string Reason);
    public union Result(Forecasted, ForecastUnavailable);

    public record Location(string Name, double Latitude, double Longitude);
    public record InvalidLocation(string Reason);
    public union LocationQuery(Location, InvalidLocation);

    public sealed class Options
    {
        public const string SectionName = "WeekForecast";

        // MET Norway updates its forecasts roughly every hour, and asks clients not to poll aggressively.
        public TimeSpan RefreshInterval { get; init; } = TimeSpan.FromMinutes(10);
    }

    public static IServiceCollection AddGetWeekForecast(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<Options>(configuration.GetSection(Options.SectionName));
        services.AddSignalR();
        services.AddSingleton<Subscriptions>();
        services.AddHostedService<Broadcaster>();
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
        app.MapGet("/week-forecast", Handle).WithName(nameof(GetWeekForecast));
        app.MapHub<WeekForecastHub>(HubPath);
    }

    private static async Task<IResult> Handle(
        string? name,
        string? latitude,
        string? longitude,
        IHttpClientFactory httpClientFactory,
        TimeProvider timeProvider,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken) =>
        ReadLocation(name, latitude, longitude) switch
        {
            InvalidLocation i => Results.BadRequest(i.Reason),
            Location location => await ExecuteAsync(location, httpClientFactory, timeProvider, cancellationToken) switch
            {
                Forecasted f => Results.Ok(f.Forecast),
                ForecastUnavailable u => LogUnavailable(loggerFactory.CreateLogger(nameof(GetWeekForecast)), location, u),
            },
        };

    private static IResult LogUnavailable(ILogger logger, Location location, ForecastUnavailable unavailable)
    {
        logger.LogWarning("Week forecast for {Location} unavailable: {Reason}", location.Name, unavailable.Reason);
        return Results.Problem("The weather forecast service is unavailable.", statusCode: StatusCodes.Status502BadGateway);
    }

    // The query string is parsed by hand rather than bound, so the endpoint and the hub (which only sees the
    // raw query string of the connection) accept exactly the same input.
    private static LocationQuery ReadLocation(string? name, string? latitude, string? longitude)
    {
        if (name is null && latitude is null && longitude is null)
        {
            return _harestua;
        }

        var trimmedName = name?.Trim() ?? "";
        if (trimmedName.Length is 0 or > MaxNameLength)
        {
            return new InvalidLocation($"The place needs a name of 1 to {MaxNameLength} characters.");
        }

        if (!TryParseCoordinate(latitude, 90, out var lat) || !TryParseCoordinate(longitude, 180, out var lon))
        {
            return new InvalidLocation("The place needs a latitude from -90 to 90 and a longitude from -180 to 180.");
        }

        // MET Norway rejects coordinates with more than four decimals.
        return new Location(trimmedName, Math.Round(lat, 4), Math.Round(lon, 4));
    }

    private static bool TryParseCoordinate(string? value, double limit, out double coordinate) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out coordinate)
        && coordinate >= -limit && coordinate <= limit;

    // Each connection asks for one place in its query string, gets that place's forecast as soon as it
    // connects, and updates from the Broadcaster after that. To change place, the client reconnects.
    public sealed class WeekForecastHub(
        Subscriptions subscriptions,
        IHttpClientFactory httpClientFactory,
        TimeProvider timeProvider,
        ILogger<WeekForecastHub> logger) : Hub
    {
        public override async Task OnConnectedAsync()
        {
            var cancellationToken = Context.ConnectionAborted;
            var query = Context.GetHttpContext()?.Request.Query;
            switch (ReadLocation(query?["name"], query?["latitude"], query?["longitude"]))
            {
                case InvalidLocation i:
                    logger.LogWarning("Rejected week forecast connection: {Reason}", i.Reason);
                    Context.Abort();
                    return;
                case Location location:
                    subscriptions.Add(Context.ConnectionId, location);
                    switch (await ExecuteAsync(location, httpClientFactory, timeProvider, cancellationToken))
                    {
                        case Forecasted f:
                            await Clients.Caller.SendAsync(ForecastUpdatedMessage, f.Forecast, cancellationToken);
                            break;
                        case ForecastUnavailable u:
                            logger.LogWarning("Week forecast for {Location} unavailable: {Reason}", location.Name, u.Reason);
                            break;
                    }

                    break;
            }

            await base.OnConnectedAsync();
        }

        public override Task OnDisconnectedAsync(Exception? exception)
        {
            subscriptions.Remove(Context.ConnectionId);
            return base.OnDisconnectedAsync(exception);
        }
    }

    // Which place each connected client follows, so the Broadcaster fetches each place once per refresh.
    public sealed class Subscriptions
    {
        private readonly ConcurrentDictionary<string, Location> _locations = new();

        public void Add(string connectionId, Location location) => _locations[connectionId] = location;

        public void Remove(string connectionId) => _locations.TryRemove(connectionId, out _);

        public IReadOnlyList<IGrouping<Location, string>> ByLocation() =>
            [.. _locations.GroupBy(pair => pair.Value, pair => pair.Key)];
    }

    private sealed class Broadcaster(
        IHubContext<WeekForecastHub> hubContext,
        Subscriptions subscriptions,
        IHttpClientFactory httpClientFactory,
        TimeProvider timeProvider,
        IOptions<Options> options,
        ILogger<Broadcaster> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(options.Value.RefreshInterval, timeProvider);
            try
            {
                while (await timer.WaitForNextTickAsync(stoppingToken))
                {
                    foreach (var group in subscriptions.ByLocation())
                    {
                        switch (await GetWeekForecast.ExecuteAsync(group.Key, httpClientFactory, timeProvider, stoppingToken))
                        {
                            case Forecasted f:
                                await hubContext.Clients.Clients([.. group]).SendAsync(ForecastUpdatedMessage, f.Forecast, stoppingToken);
                                break;
                            case ForecastUnavailable u:
                                logger.LogWarning("Week forecast for {Location} unavailable: {Reason}", group.Key.Name, u.Reason);
                                break;
                        }
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // The host is shutting down.
            }
        }
    }

    private static async Task<Result> ExecuteAsync(
        Location location,
        IHttpClientFactory httpClientFactory,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        LocationForecast? forecast;
        try
        {
            forecast = await httpClientFactory.CreateClient(HttpClientName).GetFromJsonAsync<LocationForecast>(
                string.Create(CultureInfo.InvariantCulture,
                    $"weatherapi/locationforecast/2.0/compact?lat={location.Latitude}&lon={location.Longitude}"),
                cancellationToken);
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
        var days = Summarize(forecast.Properties.Timeseries, DateOnly.FromDateTime(ToNorway(now).DateTime));
        return days.Count == 0
            ? new ForecastUnavailable("The forecast has no data for the coming week.")
            : new Forecasted(new Response(location.Name, now, days));
    }

    // Groups the forecast steps by Norwegian calendar day. The series is hourly for the first days and
    // six-hourly after that; hourly steps also carry an overlapping six-hour period, so the one-hour
    // period is preferred to avoid counting precipitation twice. A six-hour period is counted on the day
    // it starts.
    private static IReadOnlyList<Day> Summarize(IReadOnlyList<TimeStep> timeseries, DateOnly today) =>
    [
        .. timeseries
            .Select(step => (Local: ToNorway(step.Time), Step: step))
            .Where(s => DateOnly.FromDateTime(s.Local.DateTime) is var date
                && date >= today && date < today.AddDays(DayCount))
            .GroupBy(s => DateOnly.FromDateTime(s.Local.DateTime))
            .OrderBy(g => g.Key)
            .Select(g => new Day(
                g.Key,
                g.Min(s => s.Step.Data.Instant.Details.AirTemperature),
                g.Max(s => s.Step.Data.Instant.Details.AirTemperature),
                Math.Round(g.Sum(s => (s.Step.Data.Next1Hours ?? s.Step.Data.Next6Hours)?.Details.PrecipitationAmount ?? 0), 1),
                // The symbol closest to midday represents the day best.
                g.Where(s => s.Step.Data.Next6Hours?.Summary is not null)
                    .OrderBy(s => Math.Abs(s.Local.Hour - 12))
                    .Select(s => s.Step.Data.Next6Hours?.Summary?.SymbolCode)
                    .FirstOrDefault(),
                [.. g.OrderBy(s => s.Local).Select(s => ToHour(s.Local, s.Step.Data))])),
    ];

    // Like the daily total, the one-hour period is preferred over the overlapping six-hour one.
    private static Hour ToHour(DateTimeOffset local, TimeStepData data)
    {
        var (period, periodHours) = (data.Next1Hours, data.Next6Hours) switch
        {
            ({ } oneHour, _) => (oneHour, 1),
            (null, { } sixHours) => (sixHours, 6),
            (null, null) => ((Period?)null, 1),
        };
        var details = data.Instant.Details;
        return new Hour(
            local,
            details.AirTemperature,
            Math.Round(period?.Details.PrecipitationAmount ?? 0, 1),
            periodHours,
            details.WindSpeed,
            details.WindFromDirection,
            period?.Summary?.SymbolCode);
    }

    private static DateTimeOffset ToNorway(DateTimeOffset time) => TimeZoneInfo.ConvertTime(time, _norway);

    // The subset of MET Norway's locationforecast "compact" format that this slice reads.
    private record LocationForecast(ForecastProperties Properties);
    private record ForecastProperties(IReadOnlyList<TimeStep> Timeseries);
    private record TimeStep(DateTimeOffset Time, TimeStepData Data);
    private record TimeStepData(
        Instant Instant,
        [property: JsonPropertyName("next_1_hours")] Period? Next1Hours,
        [property: JsonPropertyName("next_6_hours")] Period? Next6Hours);
    private record Instant(InstantDetails Details);
    private record InstantDetails(
        [property: JsonPropertyName("air_temperature")] double AirTemperature,
        [property: JsonPropertyName("wind_speed")] double WindSpeed,
        [property: JsonPropertyName("wind_from_direction")] double WindFromDirection);
    private record Period(PeriodSummary? Summary, PeriodDetails Details);
    private record PeriodSummary([property: JsonPropertyName("symbol_code")] string SymbolCode);
    private record PeriodDetails([property: JsonPropertyName("precipitation_amount")] double PrecipitationAmount);
}
