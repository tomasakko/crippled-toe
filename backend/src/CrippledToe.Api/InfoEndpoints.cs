using System.Reflection;
using CrippledToe.Picks;
using Microsoft.Extensions.Options;

namespace CrippledToe.Api;

/// <summary>What the app sees when it asks the backend who it is talking to.</summary>
/// <param name="Recommendations">False in an information-only build: the app then hides picks and euro amounts.</param>
internal sealed record ApiInfo(string Name, string Version, string Environment, DateTimeOffset ServerTime, bool Recommendations);

internal static class InfoEndpoints
{
    public static IEndpointRouteBuilder MapInfoEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/info", (IHostEnvironment env, TimeProvider clock, IOptions<RecommendationsOptions> recommendations) => new ApiInfo(
                Name: "Crippled Toe API",
                Version: typeof(InfoEndpoints).Assembly
                    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                    ?? "0.0.0",
                Environment: env.EnvironmentName,
                ServerTime: clock.GetUtcNow(),
                Recommendations: recommendations.Value.Enabled))
            .AllowAnonymous()
            .WithName("GetInfo")
            .WithSummary("Name, version, server time, and whether picks are on.");
        return app;
    }
}
