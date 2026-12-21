using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Options;

namespace CrippledToe.Portfolio.Bitvavo;

/// <summary>
/// Euro prices from Bitvavo's public market data (no key needed): <c>/ticker/24h</c> for the price and
/// the 1D change, daily candles for 1W and 1Y, <c>/assets</c> for full coin names, and candles for the price charts.
/// About 25 weight points for the tickers plus 1 per coin and chart, out of 1,000 a minute.
/// </summary>
internal sealed class BitvavoPriceSource(BitvavoClient client, IOptions<BitvavoOptions> options, TimeProvider clock)
    : IPriceSource, IPriceHistory
{
    private const int MaxParallelCandleRequests = 4;

    // Enough daily candles to reach a year back, with a little slack.
    private const int CandleLimit = 368;

    private readonly TimedCache _cache = new(clock);

    public async Task<IReadOnlyDictionary<string, CoinQuote>> GetQuotesAsync(IReadOnlyCollection<string> symbols, CancellationToken ct)
    {
        var result = new Dictionary<string, CoinQuote>(StringComparer.OrdinalIgnoreCase);
        if (symbols.Count == 0) return result;

        var tickers = await GetTickersAsync(ct).ConfigureAwait(false);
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
                candles = await GetCandlesAsync(market, DailyCandles, ct).ConfigureAwait(false);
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

    public async Task<IReadOnlyList<PricePoint>> GetHistoryAsync(string symbol, HistoryRange range, CancellationToken ct)
    {
        var market = $"{symbol.ToUpperInvariant()}-EUR";
        var tickers = await GetTickersAsync(ct).ConfigureAwait(false);
        if (!tickers.ContainsKey(market)) return [];

        var plan = range switch
        {
            HistoryRange.Day => DayCandles,
            HistoryRange.Week => WeekCandles,
            HistoryRange.Month => MonthCandles,
            _ => DailyCandles,
        };
        var candles = await GetCandlesAsync(market, plan, ct).ConfigureAwait(false);
        var from = clock.GetUtcNow() - plan.Span;
        return [.. candles
            .Where(c => c.Start >= from && c.Close > 0)
            .OrderBy(c => c.Start)
            .Select(c => new PricePoint(c.Start, c.Close))];
    }

    /// <summary>Which candles to ask Bitvavo for, how far back they're shown, and how long they're reused.</summary>
    private sealed record CandlePlan(string Interval, int Limit, TimeSpan Span, Func<BitvavoOptions, TimeSpan> CacheDuration);

    private static readonly CandlePlan DayCandles = new("15m", 96, TimeSpan.FromDays(1), _ => TimeSpan.FromMinutes(1));
    private static readonly CandlePlan WeekCandles = new("1h", 168, TimeSpan.FromDays(7), _ => TimeSpan.FromMinutes(5));
    private static readonly CandlePlan MonthCandles = new("4h", 180, TimeSpan.FromDays(30), _ => TimeSpan.FromMinutes(15));

    // Also behind the 1W and 1Y change, so the year chart costs no extra request.
    private static readonly CandlePlan DailyCandles = new("1d", CandleLimit, TimeSpan.FromDays(365), o => o.CandleCacheDuration);

    private Task<IReadOnlyList<Candle>> GetCandlesAsync(string market, CandlePlan plan, CancellationToken ct) =>
        _cache.GetOrAddAsync($"candles:{market}:{plan.Interval}", plan.CacheDuration(options.Value),
            () => client.GetCandlesAsync(market, plan.Interval, plan.Limit, ct));

    private Task<Dictionary<string, Ticker24hDto>> GetTickersAsync(CancellationToken ct) =>
        _cache.GetOrAddAsync("tickers", options.Value.TickerCacheDuration, async () =>
            (await client.GetTickers24hAsync(ct).ConfigureAwait(false))
                .ToDictionary(t => t.Market, StringComparer.OrdinalIgnoreCase));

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
