using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Options;

namespace AnotherTest.Api.Common;

// The Next.js frontend runs on its own origin, so browsers need CORS to call the API and the hubs.
public static class FrontendCors
{
    public sealed class Settings
    {
        public string[] Origins { get; init; } = [];
    }

    public static IServiceCollection AddFrontendCors(this IServiceCollection services)
    {
        services.AddOptions<Settings>().BindConfiguration("Frontend");
        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IOptions<Settings>>((cors, frontend) =>
            cors.AddDefaultPolicy(policy => policy
                .WithOrigins(frontend.Value.Origins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                // The SignalR JavaScript client sends credentials by default.
                .AllowCredentials()));
        return services;
    }
}
