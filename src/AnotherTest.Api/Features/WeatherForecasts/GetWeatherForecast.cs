using Microsoft.AspNetCore.Http.HttpResults;

namespace AnotherTest.Api.Features.WeatherForecasts;

public static class GetWeatherForecast
{
    public record Response(DateOnly Date, int TemperatureC, string Summary)
    {
        public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
    }

    private static readonly string[] _summaries =
    [
        "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching",
    ];

    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/weatherforecast", Handle).WithName(nameof(GetWeatherForecast));

    // Only one possible outcome, so no result union: the handler returns the response directly.
    private static Ok<Response[]> Handle(TimeProvider timeProvider) =>
        TypedResults.Ok(Execute(DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime)));

    private static Response[] Execute(DateOnly today) =>
    [
        .. Enumerable.Range(1, 5).Select(index => new Response(
            today.AddDays(index),
            Random.Shared.Next(-20, 55),
            _summaries[Random.Shared.Next(_summaries.Length)])),
    ];
}
