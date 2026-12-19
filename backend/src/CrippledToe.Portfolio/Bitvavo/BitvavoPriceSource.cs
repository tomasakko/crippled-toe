using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Options;

namespace CrippledToe.Portfolio.Bitvavo;

/// <summary>
/// Euro prices from Bitvavo's public market data (no key needed): <c>/ticker/24h</c> for the price and
/// the 1D change, daily candles for 1W and 1Y, <c>/assets</c> for full coin names.
/// About 25 weight points for the tickers plus 1 per coin, out of 1,000 a minute.
/// </summary>
internal sealed class BitvavoPriceSource(BitvavoClient client, IOptions<BitvavoOptions> options, TimeProvider clock) : IPriceSource
{
    private const int MaxParallelCandleRequests = 4;

    // Enough daily candles to reach a year back, with a little slack.
    private const int CandleLimit = 368;

    private readonly TimedCache _cache = new(clock);

    public async Task<IReadOnlyDictionary<string, CoinQuote>> GetQuotesAsync(IReadOnlyCollection<string> symbols, CancellationToken ct)
    {
        var result = new Dictionary<string, CoinQuote>(StringComparer.OrdinalIgnoreCase);
        if (symbols.Count == 0) return result;

        var o = options.Value;
        var tickers = await _cache.GetOrAddAsync("tickers", o.TickerCacheDuration, async () =>
            (await client.GetTickers24hAsync(ct).ConfigureAwait(false))
                .ToDictionary(t => t.Market, StringComparer.OrdinalIgnoreCase)).ConfigureAwait(false);
        var names = await GetNamesAsync(ct).ConfigureAwait(false);

        using var gate = new SemaphoreSlim(MaxParallelCandleRequests);
        var quotes = await Task.WhenAll(symbols.Distinct(StringComparer.OrdinalIgnoreCase).Select(async symbol =>
        {
            var market = $"{symbol.ToUpperInvariant()}-EUR";
            if (!tickers.TryGetValue(market, out var ticker)) return null;
            var last = BitvavoClient.ParseNullableDecimal(ticker.Last);
            if (last is not { } price || price <= 0) return null;

            await gate.WaitAsync(ct).ConfigureAwait(false);
            IReadOnlyList<Candle> candles;
            try
            {
                candles = await _cache.GetOrAddAsync($"candles:{market}", o.CandleCacheDuration,
                    () => client.GetDailyCandlesAsync(market, CandleLimit, ct)).ConfigureAwait(false);
            }
            catch (ExchangeException)
            {
                candles = []; // 1W/1Y unknown for this coin; the price still counts.
            }
            finally
            {
                gate.Release();
            }

            var now = clock.GetUtcNow();
            return new CoinQuote(
                Symbol: symbol.ToUpperInvariant(),
                Name: names.GetValueOrDefault(symbol) ?? symbol.ToUpperInvariant(),
                PriceEur: price,
                Change1DPercent: PercentChange(BitvavoClient.ParseNullableDecimal(ticker.Open), price),
                Change1WPercent: PercentChange(PriceAt(candles, now - TimeSpan.FromDays(7)), price),
                Change1YPercent: PercentChange(PriceAt(candles, now - TimeSpan.FromDays(365)), price));
        })).ConfigureAwait(false);

        foreach (var quote in quotes)
        {
            if (quote is not null) result[quote.Symbol] = quote;
        }
        return result;
    }

    private async Task<Dictionary<string, string>> GetNamesAsync(CancellationToken ct)
    {
        try
        {
            return await _cache.GetOrAddAsync("assets", options.Value.AssetCacheDuration, async () =>
                (await client.GetAssetsAsync(ct).ConfigureAwait(false))
                    .Where(a => !string.IsNullOrWhiteSpace(a.Name))
                    .GroupBy(a => a.Symbol, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First().Name!, StringComparer.OrdinalIgnoreCase)).ConfigureAwait(false);
        }
        catch (ExchangeException)
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // names fall back to the ticker
        }
    }

    /// <summary>
    /// Closing price of the newest whole day that ended at or before <paramref name="at"/>, or null when
    /// the candles don't reach that far back (a coin listed recently). Days without trades have no candle.
    /// </summary>
    internal static decimal? PriceAt(IReadOnlyList<Candle> candlesNewestFirst, DateTimeOffset at)
    {
        foreach (var candle in candlesNewestFirst)
        {
            if (candle.Start + TimeSpan.FromDays(1) <= at) return candle.Close > 0 ? candle.Close : null;
        }
        return null;
    }

    internal static decimal? PercentChange(decimal? then, decimal now) =>
        then is { } t && t > 0 ? Math.Round((now - t) / t * 100m, 2) : null;
}
