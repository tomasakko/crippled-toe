using CrippledToe.Picks;
using Microsoft.Extensions.Options;

namespace CrippledToe.Api;

/// <summary>What <c>GET /api/rules</c> returns: the saved rules (or Starter before setup) and both presets.</summary>
internal sealed record RulesView(MoneyRules Rules, bool IsSet, MoneyRules Starter, MoneyRules RiskTaker);

internal static class PicksEndpoints
{
    /// <summary>Maps nothing when recommendations are off, so the routes answer 404.</summary>
    public static IEndpointRouteBuilder MapPicksEndpoints(this IEndpointRouteBuilder app)
    {
        if (!app.ServiceProvider.GetRequiredService<IOptions<RecommendationsOptions>>().Value.Enabled)
        {
            return app;
        }

        app.MapGet("/api/rules", (IRulesStore store) =>
                store.Read() is { } saved
                    ? new RulesView(saved, true, MoneyRules.Starter, MoneyRules.RiskTaker)
                    : new RulesView(MoneyRules.Starter, false, MoneyRules.Starter, MoneyRules.RiskTaker))
            .WithName("GetMoneyRules")
            .WithSummary("Your money rules, whether you set them yet, and the Starter and Risk taker presets.");

        app.MapPut("/api/rules", (MoneyRules body, IRulesStore store) =>
            {
                try
                {
                    store.Save(body);
                    return Results.Ok(new RulesView(body, true, MoneyRules.Starter, MoneyRules.RiskTaker));
                }
                catch (ArgumentException ex)
                {
                    return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
                }
            })
            .WithName("SaveMoneyRules");

        app.MapGet("/api/picks", (IPicksService picks, CancellationToken ct) => picks.GetAsync(ct))
            .WithName("GetPicks")
            .WithSummary("Buy or hold per coin with a euro amount inside your rules, plus \"start with\" ideas. Cached 15 minutes.");

        app.MapGet("/api/picks/history", (IPicksService picks, CancellationToken ct) => picks.GetHistoryAsync(ct))
            .WithName("GetPickHistory")
            .WithSummary("How the picks did after a week and after a month, next to Bitcoin and Ethereum, and the latest logged picks.");

        return app;
    }
}
