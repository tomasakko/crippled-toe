using CrippledToe.Portfolio.Exchanges;

namespace CrippledToe.Portfolio.Years;

/// <summary>Trades and wallet value per calendar year, in the backend's local time.</summary>
public interface IWalletYears
{
    /// <summary>This year and the five before it, which a tax return can still be changed for.</summary>
    bool IsAvailable(int year);

    Task<WalletYear> GetAsync(int year, CancellationToken ct);
}

internal sealed class WalletYears(
    IPortfolioService portfolio,
    IEnumerable<IExchangeConnector> connectors,
    IWalletHistory history,
    TimeProvider clock) : IWalletYears
{
    private const int YearsBack = 5;

    /// <summary>Looking at a year and then exporting it costs one read.</summary>
    private static readonly TimeSpan ReuseTradesFor = TimeSpan.FromMinutes(2);

    private readonly TimedCache _cache = new(clock);

    public bool IsAvailable(int year)
    {
        var thisYear = clock.GetLocalNow().Year;
        return year <= thisYear && year >= thisYear - YearsBack;
    }

    public async Task<WalletYear> GetAsync(int year, CancellationToken ct)
    {
        var sources = string.Join(',', connectors.Where(c => c.IsConfigured).Select(c => c.Id));
        var read = await _cache.GetOrAddAsync(
            $"{year}:{sources}",
            ReuseTradesFor,
            () => portfolio.GetTradesAsync(StartOf(year), StartOf(year + 1), ct),
            isWorthKeeping: trades => trades.Warnings.Count == 0).ConfigureAwait(false);

        var firstDayAfter = new DateOnly(year + 1, 1, 1);
        var days = history.All();
        return new WalletYear(
            year,
            read.Trades,
            TotalPerCoin(read.Trades),
            days.FirstOrDefault(d => d.Day.Year == year),
            days.LastOrDefault(d => d.Day.Year == year || d.Day == firstDayAfter),
            read.Warnings);
    }

    private DateTimeOffset StartOf(int year)
    {
        var midnight = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
        return new DateTimeOffset(midnight, clock.LocalTimeZone.GetUtcOffset(midnight));
    }

    private static List<CoinYear> TotalPerCoin(IReadOnlyList<ExchangeTrade> trades) =>
        [.. trades
            .GroupBy(t => t.Symbol, StringComparer.Ordinal)
            .Select(g =>
            {
                var buys = g.Where(t => t.Side == TradeSide.Buy).ToList();
                var sales = g.Where(t => t.Side == TradeSide.Sell).ToList();
                return new CoinYear(
                    g.Key, buys.Sum(t => t.Amount), buys.Sum(t => t.TotalEur), sales.Sum(t => t.Amount), sales.Sum(t => t.TotalEur));
            })
            .OrderByDescending(c => c.SpentEur + c.ReceivedEur)
            .ThenBy(c => c.Symbol, StringComparer.Ordinal)];
}
