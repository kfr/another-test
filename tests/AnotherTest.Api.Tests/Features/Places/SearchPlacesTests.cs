using System.Collections.Concurrent;
using System.Net;
using System.Text;
using AnotherTest.Api.Features.Places;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace AnotherTest.Api.Tests.Features.Places;

public sealed class SearchPlacesTests
{
    private record Place(string Name, string? Region, string? Country, double Latitude, double Longitude);
    private record Response(Place[] Places);

    private const string Geocoding = """
        { "results": [
          { "id": 3161732, "name": "Bergen", "latitude": 60.39299, "longitude": 5.32415,
            "country": "Norge", "admin1": "Vestland", "population": 213585 },
          { "id": 2949186, "name": "Bergen", "latitude": 54.41, "longitude": 13.43, "country": "Tyskland" }
        ], "generationtime_ms": 0.5 }
        """;

    [Fact]
    public async Task ReturnsMatchingPlaces()
    {
        var requests = new ConcurrentQueue<Uri>();
        using var factory = CreateFactory(HttpStatusCode.OK, Geocoding, requests);
        using var client = factory.CreateClient();

        var response = await client.GetFromJsonAsync<Response>("/places?query=%20Bergen%20");

        Assert.NotNull(response);
        Assert.Equal(
            [
                new Place("Bergen", "Vestland", "Norge", 60.39299, 5.32415),
                new Place("Bergen", null, "Tyskland", 54.41, 13.43),
            ],
            response.Places);
        Assert.Contains(requests, uri => uri.Query.StartsWith("?name=Bergen&", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ReturnsNoPlacesWhenNothingMatches()
    {
        using var factory = CreateFactory(HttpStatusCode.OK, """{ "generationtime_ms": 0.5 }""");
        using var client = factory.CreateClient();

        var response = await client.GetFromJsonAsync<Response>("/places?query=Xyzzy");

        Assert.NotNull(response);
        Assert.Empty(response.Places);
    }

    [Theory]
    [InlineData("/places")]
    [InlineData("/places?query=%20%20")]
    public async Task RejectsAnEmptySearch(string route)
    {
        using var factory = CreateFactory(HttpStatusCode.OK, Geocoding);
        using var client = factory.CreateClient();

        var response = await client.GetAsync(route);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ReturnsBadGatewayWhenSearchServiceFails()
    {
        using var factory = CreateFactory(HttpStatusCode.ServiceUnavailable, "");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/places?query=Bergen");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    private static WebApplicationFactory<Program> CreateFactory(
        HttpStatusCode status, string body, ConcurrentQueue<Uri>? requests = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
                services.AddHttpClient(SearchPlaces.HttpClientName)
                    .ConfigurePrimaryHttpMessageHandler(() => new StubHandler(status, body, requests ?? new()))));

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
