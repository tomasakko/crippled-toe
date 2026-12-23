using System.Globalization;
using CrippledToe.News;
using CrippledToe.News.Takes;
using CrippledToe.Portfolio;
using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Logging;

namespace CrippledToe.Picks;

/// <summary>The pick history with how the picks did. What <c>GET /api/picks/history</c> returns.</summary>
/// <param name="Scores">After a week, then after a month.</param>
/// <param name="Recent">Newest first.</param>
public sealed record PickHistory(IReadOnlyList<PickScore> Scores, IReadOnlyList<LoggedPick> Recent);

public interface IPicksService
{
    Task<PicksResult> GetAsync(CancellationToken ct = default);

    Task<PickHistory> GetHistoryAsync(CancellationToken ct = default);
}

/// <summary>
/// Gathers holdings, prices and news takes for your coins plus the well-known ones, and lets
/// <see cref="PickEngine"/> turn them into amounts. Results are cached, since news takes are slow to make.
/// </summary>
internal sealed partial class PicksService(
    IRulesStore rules,
    IPortfolioService portfolio,
    IPriceSource prices,
    IPriceHistory priceHistory,
    ICoinNews news,
    IPickLog log,
    TimeProvider clock,
    ILogger<PicksService> logger) : IPicksService, IDisposable
{
    public static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(15);
    public const int MaxCoins = 12;
    public const int MaxRecentHistory = 100;
    private const int ParallelNewsReads = 2;

    private readonly SemaphoreSlim _gate = new(1, 1);
    private (string Key, PicksResult Result)? _cached;

    public async Task<PicksResult> GetAsync(CancellationToken ct = default)
    {
        var saved = rules.Read();
        var current = saved ?? MoneyRules.Starter;
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            // Wallet and buys are read every time, so a buy or deposit changes the picks at once.
            var warnings = new List<string>();
            var wallet = await WalletAsync(warnings, ct).ConfigureAwait(false);
            var spent = await SpentAsync(current, warnings, ct).ConfigureAwait(false);
            var key = CacheKey(current, wallet, spent, warnings);
            if (_cached is { } c && c.Key == key && c.Result.MadeAt + CacheFor > clock.GetUtcNow())
            {
                return c.Result with { RulesSet = saved is not null };
            }
            var result = await MakeAsync(current, saved is not null, wallet, spent, warnings, ct).ConfigureAwait(false);
            _cached = (key, result);
            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();

    public async Task<PickHistory> GetHistoryAsync(CancellationToken ct = default)
    {
        if (log.CoinsToJudge() is { Count: > 0 } due)
        {
            log.Judge(await DailyPricesAsync(due, ct).ConfigureAwait(false));
        }
        var all = log.All();
        return new PickHistory(PickJudge.Scores(all), [.. all.Reverse().Take(MaxRecentHistory)]);
    }

    /// <summary>A coin whose prices can't be read is left out, so its picks are judged a next time.</summary>
    private async Task<Dictionary<string, IReadOnlyList<PricePoint>>> DailyPricesAsync(IReadOnlyCollection<string> symbols, CancellationToken ct)
    {
        var prices = new Dictionary<string, IReadOnlyList<PricePoint>>(StringComparer.Ordinal);
        foreach (var symbol in symbols)
        {
            try
            {
                prices[symbol] = await priceHistory.GetHistoryAsync(symbol, HistoryRange.Year, ct).ConfigureAwait(false);
            }
            catch (ExchangeException ex)
            {
                LogPricesFailed(logger, symbol, ex);
            }
        }
        return prices;
    }

    private async Task<PicksResult> MakeAsync(
        MoneyRules current, bool rulesSet, Wallet wallet, Spending spent, List<string> warnings, CancellationToken ct)
    {
        var holdings = wallet.Holdings;
        var candidates = CoinsToRead(holdings.Keys);
        var quotes = await QuotesAsync(candidates, warnings, ct).ConfigureAwait(false);
        // Picks only cover what Bitvavo sells; without any prices we can't tell, so then every coin stays.
        var symbols = quotes.Count == 0 ? candidates : [.. candidates.Where(s => quotes.GetValueOrDefault(s)?.IsOnBitvavo == true)];
        if (candidates.Except(symbols, StringComparer.Ordinal).Where(holdings.ContainsKey).ToList() is { Count: > 0 } leftOut)
        {
            warnings.Add($"No picks for {string.Join(", ", leftOut)}: Bitvavo doesn't sell {(leftOut.Count == 1 ? "it" : "them")}.");
        }
        var newsBySymbol = await NewsAsync(symbols, warnings, ct).ConfigureAwait(false);

        var signals = symbols.Select(symbol => new CoinSignal(
                symbol,
                quotes.GetValueOrDefault(symbol)?.Name ?? KnownCoins.Find(symbol).Name,
                holdings.GetValueOrDefault(symbol),
                holdings.ContainsKey(symbol),
                quotes.GetValueOrDefault(symbol),
                newsBySymbol.GetValueOrDefault(symbol)))
            .ToList();

        if (newsBySymbol.Count > 0 && newsBySymbol.Values.All(n => n.Take.State == TakeState.NotConfigured))
        {
            warnings.Add("No AI take yet: add an Anthropic key on the backend, so picks can read the news and suggest new coins.");
        }
        var picks = PickEngine.Suggest(current, holdings.Values.Sum(), signals, spent.ThisBudget, spent.SteadyWindow);
        // An idea held back only by this period's limits is not a call on the market, so it isn't judged.
        log.Record(picks.Where(p => p.IsHeld || p.Action == PickAction.Buy), quotes.ToDictionary(q => q.Key, q => q.Value.PriceEur, StringComparer.Ordinal));
        var spentTotal = spent.ThisBudget.Values.Sum();
        var suggested = picks.Sum(p => p.SuggestedEur);
        if (suggested > wallet.CashEur)
        {
            warnings.Add($"These picks add up to {PickEngine.Money(suggested)} and you have {PickEngine.Money(wallet.CashEur)} in cash: deposit {PickEngine.Money(suggested - wallet.CashEur)} to follow them all.");
        }
        return new PicksResult(
            clock.GetUtcNow(),
            current,
            rulesSet,
            suggested,
            spentTotal,
            current.HasBudget ? Math.Max(0, current.BudgetEur - spentTotal) : null,
            wallet.CashEur,
            picks,
            warnings);
    }

    /// <summary>Your coins first, then the well-known ones, up to <see cref="MaxCoins"/>.</summary>
    internal static List<string> CoinsToRead(IEnumerable<string> held) =>
        [.. held.Concat(KnownCoins.All.Select(c => c.Symbol)).Distinct(StringComparer.Ordinal).Take(MaxCoins)];

    /// <summary>Value in euros per coin held, plus euro cash.</summary>
    private sealed record Wallet(Dictionary<string, decimal> Holdings, decimal CashEur);

    /// <summary>Euros spent per coin since the budget period started, and since the current steady-buying window did.</summary>
    private sealed record Spending(Dictionary<string, decimal> ThisBudget, Dictionary<string, decimal> SteadyWindow);

    /// <summary>An unreachable exchange gives a warning and counts as empty.</summary>
    private async Task<Wallet> WalletAsync(List<string> warnings, CancellationToken ct)
    {
        var snapshot = await portfolio.GetPortfolioAsync(ct).ConfigureAwait(false);
        warnings.AddRange(snapshot.Exchanges
            .Where(e => e.State == ExchangeState.Error)
            .Select(e => $"Your {e.Name} coins could not be read ({e.Message}), so they count as new."));
        var holdings = snapshot.Holdings
            .Where(h => h.Amount > 0)
            .ToDictionary(h => h.Symbol, h => h.ValueEur ?? 0, StringComparer.Ordinal);
        return new Wallet(holdings, snapshot.CashEur);
    }

    /// <summary>Reads the buys once, from the start of whichever period began first, in the backend's own time zone.</summary>
    private async Task<Spending> SpentAsync(MoneyRules current, List<string> warnings, CancellationToken ct)
    {
        DateTimeOffset? budgetStart = current.HasBudget ? PeriodStart(current.BudgetPeriod, clock) : null;
        DateTimeOffset? steadyStart = current.SteadyBuying ? PeriodStart(PickEngine.SteadyWindow(current), clock) : null;
        if ((budgetStart ?? steadyStart) is not { } first) return new Spending(SpentSince([], null), SpentSince([], null));

        var since = steadyStart < first ? steadyStart.Value : first;
        var history = await portfolio.GetTradesAsync(since, until: null, ct).ConfigureAwait(false);
        warnings.AddRange(history.Warnings.Select(w => $"{w} Missing buys don't count against the budget."));
        var buys = history.Trades.Where(t => t.Side == TradeSide.Buy).ToList();
        return new Spending(SpentSince(buys, budgetStart), SpentSince(buys, steadyStart));
    }

    /// <summary>Per coin; nothing when <paramref name="start"/> is null.</summary>
    private static Dictionary<string, decimal> SpentSince(List<ExchangeTrade> buys, DateTimeOffset? start) => buys
        .Where(b => b.At >= start)
        .GroupBy(b => b.Symbol, StringComparer.Ordinal)
        .ToDictionary(g => g.Key, g => g.Sum(b => b.TotalEur), StringComparer.Ordinal);

    /// <summary>Midnight on the first of the month, or on Monday for a weekly budget, local time.</summary>
    internal static DateTimeOffset PeriodStart(BudgetPeriod period, TimeProvider clock)
    {
        var zone = clock.LocalTimeZone;
        var today = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).Date;
        var start = period == BudgetPeriod.Week
            ? today.AddDays(-(((int)today.DayOfWeek + 6) % 7))
            : new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Unspecified);
        return new DateTimeOffset(start, zone.GetUtcOffset(start));
    }

    /// <summary>Changes with the rules, the coins held, the cash, this period's buys and what couldn't be read; not on every price move.</summary>
    private static string CacheKey(MoneyRules current, Wallet wallet, Spending spent, List<string> warnings) => string.Join(
        '|',
        current.ToString(),
        string.Join(',', wallet.Holdings.Keys.Order(StringComparer.Ordinal)),
        wallet.CashEur.ToString(CultureInfo.InvariantCulture),
        SpentKey(spent.ThisBudget),
        SpentKey(spent.SteadyWindow),
        string.Join(' ', warnings));

    private static string SpentKey(Dictionary<string, decimal> spent) => string.Join(
        ',',
        spent.OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => $"{s.Key}={s.Value.ToString(CultureInfo.InvariantCulture)}"));

    private async Task<IReadOnlyDictionary<string, CoinQuote>> QuotesAsync(List<string> symbols, List<string> warnings, CancellationToken ct)
    {
        if (symbols.Count == 0) return new Dictionary<string, CoinQuote>();
        try
        {
            return await prices.GetQuotesAsync(symbols, ct).ConfigureAwait(false);
        }
        catch (ExchangeException ex)
        {
            warnings.Add($"Prices could not be read ({ex.Message}), so cool-downs are not checked.");
            return new Dictionary<string, CoinQuote>();
        }
    }

    private async Task<Dictionary<string, CoinNews>> NewsAsync(IReadOnlyList<string> symbols, List<string> warnings, CancellationToken ct)
    {
        using var gate = new SemaphoreSlim(ParallelNewsReads);
        var reads = symbols.Select(async symbol =>
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                return (Symbol: symbol, News: await news.GetAsync(symbol, ct).ConfigureAwait(false));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogNewsFailed(logger, symbol, ex);
                return (Symbol: symbol, News: (CoinNews?)null);
            }
            finally
            {
                gate.Release();
            }
        });
        var results = await Task.WhenAll(reads).ConfigureAwait(false);
        var failed = results.Where(r => r.News is null).Select(r => r.Symbol).ToList();
        if (failed.Count > 0) warnings.Add($"No news could be read for {string.Join(", ", failed)}.");
        return results.Where(r => r.News is not null).ToDictionary(r => r.Symbol, r => r.News!, StringComparer.Ordinal);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Daily prices of {Symbol} could not be read, so its picks are judged later")]
    private static partial void LogPricesFailed(ILogger logger, string symbol, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "News for {Symbol} failed while making picks")]
    private static partial void LogNewsFailed(ILogger logger, string symbol, Exception exception);
}
