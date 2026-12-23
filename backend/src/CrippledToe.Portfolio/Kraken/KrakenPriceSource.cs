using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Logging;

namespace CrippledToe.Portfolio.Kraken;

/// <summary>
/// Euro prices from Kraken's public candles (no key needed). The newest 15-minute candle holds the last
/// price, so a coin costs two calls: that one and the daily candles.
/// </summary>
internal sealed partial class KrakenPriceSource(KrakenClient client, TimeProvider clock, ILogger<KrakenPriceSource> logger) : IPriceHistory
{
    private const int MaxParallelRequests = 2;

    private readonly TimedCache _cache = new(clock);

    /// <summary>Quotes for the coins Kraken has; a coin that can't be read is left out, so the others still show.</summary>
    public async Task<IReadOnlyDictionary<string, CoinQuote>> GetQuotesAsync(IReadOnlyCollection<string> symbols, CancellationToken ct)
    {
        using var gate = new SemaphoreSlim(MaxParallelRequests);
        var quotes = await Task.WhenAll(symbols.Distinct(StringComparer.OrdinalIgnoreCase).Select(async symbol =>
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                return await GetQuoteAsync(symbol.ToUpperInvariant(), ct).ConfigureAwait(false);
            }
            catch (ExchangeException ex)
            {
                LogQuoteFailed(logger, symbol, ex.Kind, ex.Message);
                return null;
            }
            finally
            {
                gate.Release();
            }
        })).ConfigureAwait(false);
        return quotes.OfType<CoinQuote>().ToDictionary(q => q.Symbol, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlyList<PricePoint>> GetHistoryAsync(string symbol, HistoryRange range, CancellationToken ct)
    {
        var plan = CandlePlan.For(range);
        var candles = await GetCandlesAsync(symbol.ToUpperInvariant(), plan, ct).ConfigureAwait(false);
        return Candles.ToHistory(candles, plan, clock.GetUtcNow());
    }

    private async Task<CoinQuote?> GetQuoteAsync(string symbol, CancellationToken ct)
    {
        var recent = await GetCandlesAsync(symbol, CandlePlan.Day, ct).ConfigureAwait(false);
        if (recent.Count == 0 || recent[0].Close <= 0) return null;

        var price = recent[0].Close;
        var daily = await GetCandlesAsync(symbol, CandlePlan.Year, ct).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        return new CoinQuote(
            Symbol: symbol,
            Name: symbol,
            PriceEur: price,
            Change1DPercent: Candles.ChangeSince(recent, CandlePlan.Day, TimeSpan.FromDays(1), price, now),
            Change1WPercent: Candles.ChangeSince(daily, CandlePlan.Year, TimeSpan.FromDays(7), price, now),
            Change1YPercent: Candles.ChangeSince(daily, CandlePlan.Year, TimeSpan.FromDays(365), price, now),
            IsOnBitvavo: false);
    }

    private Task<IReadOnlyList<Candle>> GetCandlesAsync(string symbol, CandlePlan plan, CancellationToken ct) =>
        _cache.GetOrAddAsync($"{symbol}:{plan.Interval}", plan.CacheDuration,
            () => client.GetCandlesAsync(symbol, plan.Interval, clock.GetUtcNow() - plan.Interval * plan.Count, ct));

    [LoggerMessage(Level = LogLevel.Warning, Message = "Kraken price of {Symbol} failed ({Kind}): {Reason}")]
    private static partial void LogQuoteFailed(ILogger logger, string symbol, ExchangeErrorKind kind, string reason);
}
