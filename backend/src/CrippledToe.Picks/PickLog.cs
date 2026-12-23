using CrippledToe.Core.Storage;
using CrippledToe.Portfolio.Exchanges;

namespace CrippledToe.Picks;

/// <summary>A pick as it was given, with the prices of that moment and, later, how it did.</summary>
/// <param name="Basket">What Bitcoin and Ethereum cost at that moment; null when unknown.</param>
/// <param name="AfterWeek">Null until <see cref="PickJudge.WeekDays"/> days have passed. Never changes after that.</param>
/// <param name="AfterMonth">Null until <see cref="PickJudge.MonthDays"/> days have passed. Never changes after that.</param>
public sealed record LoggedPick(
    DateOnly Day,
    string Symbol,
    PickAction Action,
    decimal SuggestedEur,
    decimal? PriceEur,
    BasketPrices? Basket = null,
    PickResult? AfterWeek = null,
    PickResult? AfterMonth = null);

/// <summary>The yardstick for picks: the same euros, half in Bitcoin and half in Ethereum.</summary>
public sealed record BasketPrices(decimal BtcEur, decimal EthEur);

/// <summary>Price change since the pick, next to what <see cref="BasketPrices"/> did over the same days.</summary>
public sealed record PickResult(decimal ChangePercent, decimal? BasketChangePercent);

/// <summary>The pick history: one entry per coin per day.</summary>
public interface IPickLog
{
    void Record(IEnumerable<Pick> picks, IReadOnlyDictionary<string, decimal> pricesEur);

    /// <summary>Coins whose prices <see cref="Judge"/> needs now; empty when no pick is due.</summary>
    IReadOnlyCollection<string> CoinsToJudge();

    /// <summary>Fixes the result of every pick that is due, from daily prices per coin.</summary>
    void Judge(IReadOnlyDictionary<string, IReadOnlyList<PricePoint>> dailyPrices);

    IReadOnlyList<LoggedPick> All();
}

internal sealed class PickLog(IValueStore store, TimeProvider clock) : IPickLog
{
    public const string StoreName = "picks-log";
    public const int MaxEntries = 5000;

    private readonly IStoredValue<List<LoggedPick>> _log = store.Open<List<LoggedPick>>(StoreName, () => []);

    private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    public void Record(IEnumerable<Pick> picks, IReadOnlyDictionary<string, decimal> pricesEur)
    {
        var today = Today;
        decimal? PriceOf(string symbol) => pricesEur.TryGetValue(symbol, out var price) ? price : null;
        var basket = PriceOf(PickJudge.Bitcoin) is { } btc && PriceOf(PickJudge.Ethereum) is { } eth ? new BasketPrices(btc, eth) : null;
        var entries = picks
            .Select(p => new LoggedPick(today, p.Symbol, p.Action, p.SuggestedEur, PriceOf(p.Symbol), basket))
            .ToList();
        if (entries.Count == 0) return;

        _log.Update(all =>
        {
            // The first pick of the day per coin counts, so refreshing the screen can't rewrite history.
            var logged = all.Where(e => e.Day == today).Select(e => e.Symbol).ToHashSet(StringComparer.Ordinal);
            var added = entries.Where(e => !logged.Contains(e.Symbol)).ToList();
            return added.Count == 0 ? all : [.. all.Concat(added).TakeLast(MaxEntries)];
        });
    }

    public IReadOnlyCollection<string> CoinsToJudge()
    {
        var today = Today;
        var due = _log.Read().Where(p => PickJudge.IsDue(p, today)).Select(p => p.Symbol).ToHashSet(StringComparer.Ordinal);
        if (due.Count > 0) due.UnionWith([PickJudge.Bitcoin, PickJudge.Ethereum]);
        return due;
    }

    public void Judge(IReadOnlyDictionary<string, IReadOnlyList<PricePoint>> dailyPrices)
    {
        var today = Today;
        _log.Update(all => [.. all.Select(p => PickJudge.IsDue(p, today) ? PickJudge.Judge(p, dailyPrices, today) : p)]);
    }

    public IReadOnlyList<LoggedPick> All() => _log.Read();
}
