using CrippledToe.Core;
using CrippledToe.Portfolio;
using CrippledToe.Portfolio.Exchanges;

namespace CrippledToe.Api;

/// <summary>What <c>GET /api/prices/history</c> returns: prices per coin, oldest first. Coins without a chart are left out.</summary>
internal sealed record PriceHistoryView(string Range, IReadOnlyDictionary<string, IReadOnlyList<PricePoint>> Coins);

/// <summary>What <c>GET /api/portfolio/history</c> returns: one value per saved day, oldest first.</summary>
internal sealed record WalletHistoryView(IReadOnlyList<WalletValue> Days);

internal sealed record WalletValue(DateTimeOffset ReadAt, decimal TotalEur);

internal static class PortfolioEndpoints
{
    /// <summary>Most coins one chart request may ask for.</summary>
    internal const int MaxHistorySymbols = 25;

    private const int MaxParallelHistoryRequests = 4;

    public static IEndpointRouteBuilder MapPortfolioEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/portfolio", (IPortfolioService portfolio, CancellationToken ct) => portfolio.GetPortfolioAsync(ct))
            .WithName("GetPortfolio")
            .WithSummary("Holdings from every connected exchange, valued in euros, with the state of each exchange.");

        app.MapGet("/api/portfolio/history", (IWalletHistory history) =>
                new WalletHistoryView([.. history.All().Select(d => new WalletValue(d.ReadAt, d.TotalEur))]))
            .WithName("GetWalletHistory")
            .WithSummary("What the whole wallet was worth on every saved day, deposits and withdrawals included.");

        app.MapGet("/api/prices/history", async Task<IResult> (string? symbols, string? range, IPriceHistory history, CancellationToken ct) =>
            {
                if (!HistoryRanges.TryParse(range, out var parsedRange))
                {
                    return Results.Problem("range must be 1D, 1W, 1M or 1Y.", statusCode: StatusCodes.Status400BadRequest);
                }
                var tickers = new List<string>();
                foreach (var raw in (symbols ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (!Ticker.TryNormalize(raw, out var ticker))
                    {
                        return Results.Problem($"'{raw}' is not a coin ticker.", statusCode: StatusCodes.Status400BadRequest);
                    }
                    if (!tickers.Contains(ticker)) tickers.Add(ticker);
                }
                if (tickers.Count is 0 or > MaxHistorySymbols)
                {
                    return Results.Problem($"Ask for 1 to {MaxHistorySymbols} coins.", statusCode: StatusCodes.Status400BadRequest);
                }

                using var gate = new SemaphoreSlim(MaxParallelHistoryRequests);
                var charts = await Task.WhenAll(tickers.Select(async ticker =>
                {
                    await gate.WaitAsync(ct).ConfigureAwait(false);
                    try
                    {
                        return (ticker, Points: await history.GetHistoryAsync(ticker, parsedRange, ct).ConfigureAwait(false));
                    }
                    catch (ExchangeException)
                    {
                        return (ticker, Points: (IReadOnlyList<PricePoint>)[]); // no chart for this coin; the others still show
                    }
                    finally
                    {
                        gate.Release();
                    }
                })).ConfigureAwait(false);

                return Results.Ok(new PriceHistoryView(
                    parsedRange.Label(),
                    charts.Where(c => c.Points.Count > 0).ToDictionary(c => c.ticker, c => c.Points)));
            })
            .WithName("GetPriceHistory")
            .WithSummary("Euro price charts for up to 25 coins over 1D, 1W, 1M or 1Y, from Bitvavo's public candles.");
        return app;
    }
}
