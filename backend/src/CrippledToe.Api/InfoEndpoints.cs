using System.Reflection;

namespace CrippledToe.Api;

/// <summary>What the app sees when it asks the backend who it is talking to.</summary>
internal sealed record ApiInfo(string Name, string Version, string Environment, DateTimeOffset ServerTime);

internal static class InfoEndpoints
{
    public static IEndpointRouteBuilder MapInfoEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/info", (IHostEnvironment env, TimeProvider clock) => new ApiInfo(
                Name: "Crippled Toe API",
                Version: typeof(InfoEndpoints).Assembly
                    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                    ?? "0.0.0",
                Environment: env.EnvironmentName,
                ServerTime: clock.GetUtcNow()))
            .AllowAnonymous()
            .WithName("GetInfo")
            .WithSummary("Name, version and server time of the API.");
        return app;
    }
}
