using System.Security.Cryptography;
using CrippledToe.Portfolio.Bitvavo;
using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Options;

namespace CrippledToe.Portfolio.Live;

/// <summary>
/// Fake live prices for demos and for checking the app without a live connection: every interval each
/// watched coin takes a small random step (at most 0.3%) from its latest real price.
/// </summary>
internal sealed class SimulatedTickerFeed(IPriceSource prices, IOptions<LivePriceOptions> options, TimeProvider clock) : ITickerFeed
{
    private const int MaxStepBasisPoints = 30;
    private const decimal FallbackStartPrice = 100m;

    public async Task RunAsync(WatchList watchList, Func<PriceTick, ValueTask> onTick, CancellationToken ct)
    {
        var current = new Dictionary<string, (decimal Price, decimal? Open)>(StringComparer.Ordinal);
        using var timer = new PeriodicTimer(options.Value.SimulatedInterval, clock);
        while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
        {
            var symbols = watchList.Symbols;
            var missing = symbols.Where(s => !current.ContainsKey(s)).ToList();
            if (missing.Count > 0) await AddStartPricesAsync(current, missing, ct).ConfigureAwait(false);

            foreach (var symbol in symbols)
            {
                var (price, open) = current[symbol];
                var step = 1m + RandomNumberGenerator.GetInt32(-MaxStepBasisPoints, MaxStepBasisPoints + 1) / 10_000m;
                var next = Math.Round(price * step, price < 1 ? 6 : 2);
                current[symbol] = (next, open);
                await onTick(new PriceTick(symbol, next, BitvavoPriceSource.PercentChange(open, next), clock.GetUtcNow())).ConfigureAwait(false);
            }
        }
    }

    private async Task AddStartPricesAsync(Dictionary<string, (decimal, decimal?)> current, List<string> symbols, CancellationToken ct)
    {
        IReadOnlyDictionary<string, CoinQuote> quotes;
        try
        {
            quotes = await prices.GetQuotesAsync(symbols, ct).ConfigureAwait(false);
        }
        catch (ExchangeException)
        {
            quotes = new Dictionary<string, CoinQuote>();
        }
        foreach (var symbol in symbols)
        {
            var quote = quotes.GetValueOrDefault(symbol);
            var price = quote?.PriceEur ?? FallbackStartPrice;
            var open = quote?.Change1DPercent is { } pct ? price / (1 + pct / 100m) : (decimal?)null;
            current[symbol] = (price, open);
        }
    }
}
