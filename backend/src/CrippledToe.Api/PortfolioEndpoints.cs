using CrippledToe.Portfolio;

namespace CrippledToe.Api;

internal static class PortfolioEndpoints
{
    public static IEndpointRouteBuilder MapPortfolioEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/portfolio", (IPortfolioService portfolio, CancellationToken ct) => portfolio.GetPortfolioAsync(ct))
            .WithName("GetPortfolio")
            .WithSummary("Holdings from every connected exchange, valued in euros, with the state of each exchange.");
        return app;
    }
}
