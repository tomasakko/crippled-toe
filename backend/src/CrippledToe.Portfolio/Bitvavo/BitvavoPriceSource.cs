using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Options;

namespace CrippledToe.Portfolio.Bitvavo;

/// <summary>
/// Euro prices from Bitvavo's public market data (no key needed): <c>/ticker/24h</c> for the price and
/// the 1D change, daily candles for 1W and 1Y, <c>/assets</c> for full coin names, and candles for the price charts.
/// About 25 weight points for the tickers plus 1 per coin and chart, out of 1,000 a minute.
/// </summary>
internal sealed class BitvavoPriceSource(BitvavoClient client, IOptions<BitvavoOptions> options, TimeProvider clock)
    : IPriceHistory
{
    private const int MaxParallelCandleRequests = 4;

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
            var market = MarketOf(symbol);
            if (!tickers.TryGetValue(market, out var ticker)) return null;
            if (LastPrice(ticker) is not { } price) return null;

            await gate.WaitAsync(ct).ConfigureAwait(false);
            IReadOnlyList<Candle> candles;
            try
            {
                candles = await GetCandlesAsync(market, CandlePlan.Year, ct).ConfigureAwait(false);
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
                Change1DPercent: Candles.PercentChange(JsonText.ParseNullableDecimal(ticker.Open), price),
                Change1WPercent: Candles.ChangeSince(candles, CandlePlan.Year, TimeSpan.FromDays(7), price, now),
                Change1YPercent: Candles.ChangeSince(candles, CandlePlan.Year, TimeSpan.FromDays(365), price, now));
        })).ConfigureAwait(false);

        foreach (var quote in quotes)
        {
            if (quote is not null) result[quote.Symbol] = quote;
        }
        return result;
    }

    /// <summary>Whether Bitvavo trades this coin for euros. A stopped market stays in its list, without a price.</summary>
    public async Task<bool> IsListedAsync(string symbol, CancellationToken ct) =>
        (await GetTickersAsync(ct).ConfigureAwait(false)).GetValueOrDefault(MarketOf(symbol)) is { } ticker && LastPrice(ticker) is not null;

    public async Task<IReadOnlyList<PricePoint>> GetHistoryAsync(string symbol, HistoryRange range, CancellationToken ct)
    {
        if (!await IsListedAsync(symbol, ct).ConfigureAwait(false)) return [];

        var plan = CandlePlan.For(range);
        var candles = await GetCandlesAsync(MarketOf(symbol), plan, ct).ConfigureAwait(false);
        return Candles.ToHistory(candles, plan, clock.GetUtcNow());
    }

    private static decimal? LastPrice(Ticker24hDto ticker) =>
        JsonText.ParseNullableDecimal(ticker.Last) is { } price && price > 0 ? price : null;

    private static string MarketOf(string symbol) => $"{symbol.ToUpperInvariant()}-EUR";

    private Task<IReadOnlyList<Candle>> GetCandlesAsync(string market, CandlePlan plan, CancellationToken ct) =>
        _cache.GetOrAddAsync($"candles:{market}:{plan.Interval}", plan.CacheDuration,
            () => client.GetCandlesAsync(market, IntervalName(plan.Interval), plan.Count, ct));

    /// <summary>Bitvavo's name for a candle length, e.g. <c>15m</c>, <c>4h</c> or <c>1d</c>.</summary>
    private static string IntervalName(TimeSpan interval) =>
        interval.TotalDays >= 1 ? $"{interval.Days}d" : interval.TotalHours >= 1 ? $"{interval.Hours}h" : $"{interval.Minutes}m";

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
}
