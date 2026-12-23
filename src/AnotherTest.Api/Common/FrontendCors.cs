namespace AnotherTest.Api.Common;

// The Next.js frontend runs on its own origin and talks to the API and the SignalR hubs directly.
public static class FrontendCors
{
    public const string PolicyName = "Frontend";

    public sealed class Options
    {
        public const string SectionName = "Frontend";

        public string[] AllowedOrigins { get; init; } = [];
    }

    public static IServiceCollection AddFrontendCors(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(Options.SectionName).Get<Options>() ?? new Options();
        services.AddCors(cors => cors.AddPolicy(PolicyName, policy => policy
            .WithOrigins(options.AllowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            // SignalR's negotiate request sends credentials.
            .AllowCredentials()));
        return services;
    }
}
