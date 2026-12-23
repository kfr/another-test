using System.Text.Json;

namespace AnotherTest.Api.Features.Places;

public static class SearchPlaces
{
    public const string HttpClientName = nameof(SearchPlaces);

    private const int MaxResults = 10;
    private const int MaxQueryLength = 100;

    public record Place(string Name, string? Region, string? Country, double Latitude, double Longitude);
    public record Response(IReadOnlyList<Place> Places);

    public record Found(Response Result);
    public record InvalidQuery(string Reason);
    public record SearchUnavailable(string Reason);
    public union Result(Found, InvalidQuery, SearchUnavailable);

    public static IServiceCollection AddSearchPlaces(this IServiceCollection services)
    {
        // Open-Meteo's geocoding API is free, needs no key and covers the whole world, as MET's forecast does.
        services.AddHttpClient(HttpClientName, client =>
            client.BaseAddress = new Uri("https://geocoding-api.open-meteo.com/"));
        return services;
    }

    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/places", Handle).WithName(nameof(SearchPlaces));

    private static async Task<IResult> Handle(
        string? query,
        IHttpClientFactory httpClientFactory,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken) =>
        await ExecuteAsync(query, httpClientFactory, cancellationToken) switch
        {
            Found f => Results.Ok(f.Result),
            InvalidQuery i => Results.BadRequest(i.Reason),
            SearchUnavailable u => LogUnavailable(loggerFactory.CreateLogger(nameof(SearchPlaces)), u),
        };

    private static IResult LogUnavailable(ILogger logger, SearchUnavailable unavailable)
    {
        logger.LogWarning("Place search unavailable: {Reason}", unavailable.Reason);
        return Results.Problem("The place search service is unavailable.", statusCode: StatusCodes.Status502BadGateway);
    }

    private static async Task<Result> ExecuteAsync(
        string? query,
        IHttpClientFactory httpClientFactory,
        CancellationToken cancellationToken)
    {
        var name = query?.Trim() ?? "";
        if (name.Length == 0)
        {
            return new InvalidQuery("Search for a place by name.");
        }

        if (name.Length > MaxQueryLength)
        {
            return new InvalidQuery($"The search can be at most {MaxQueryLength} characters.");
        }

        GeocodingResponse? geocoding;
        try
        {
            geocoding = await httpClientFactory.CreateClient(HttpClientName).GetFromJsonAsync<GeocodingResponse>(
                $"v1/search?name={Uri.EscapeDataString(name)}&count={MaxResults}&language=nb&format=json",
                cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            return new SearchUnavailable(exception.Message);
        }
        catch (JsonException exception)
        {
            return new SearchUnavailable(exception.Message);
        }

        if (geocoding is null)
        {
            return new SearchUnavailable("Empty search response.");
        }

        // Open-Meteo leaves out "results" when nothing matches.
        return new Found(new Response(
        [
            .. (geocoding.Results ?? []).Select(r => new Place(r.Name, r.Admin1, r.Country, r.Latitude, r.Longitude)),
        ]));
    }

    // The subset of Open-Meteo's geocoding format that this slice reads.
    private record GeocodingResponse(IReadOnlyList<GeocodingResult>? Results);
    private record GeocodingResult(string Name, double Latitude, double Longitude, string? Admin1, string? Country);
}
