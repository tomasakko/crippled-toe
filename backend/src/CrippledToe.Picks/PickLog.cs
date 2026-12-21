using CrippledToe.Core.Storage;

namespace CrippledToe.Picks;

/// <summary>A pick as it was given, so its accuracy can be checked later.</summary>
public sealed record LoggedPick(DateOnly Day, string Symbol, PickAction Action, decimal SuggestedEur, decimal? PriceEur);

/// <summary>How a logged pick did: the price change since, and whether that went the way the pick said.</summary>
/// <param name="WasRight">Null until the pick is <see cref="PickLog.JudgeAfterDays"/> days old or without prices.</param>
public sealed record PickOutcome(LoggedPick Pick, decimal? PriceNowEur, decimal? ChangePercent, bool? WasRight);

/// <summary>The pick history: one entry per coin per day.</summary>
public interface IPickLog
{
    void Record(IEnumerable<Pick> picks, IReadOnlyDictionary<string, decimal> pricesEur);

    IReadOnlyList<LoggedPick> All();
}

internal sealed class PickLog(IValueStore store, TimeProvider clock) : IPickLog
{
    public const string StoreName = "picks-log";
    public const int MaxEntries = 5000;
    public const int JudgeAfterDays = 7;

    private readonly IStoredValue<List<LoggedPick>> _log = store.Open<List<LoggedPick>>(StoreName, () => []);

    public void Record(IEnumerable<Pick> picks, IReadOnlyDictionary<string, decimal> pricesEur)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var entries = picks
            .Select(p => new LoggedPick(today, p.Symbol, p.Action, p.SuggestedEur, pricesEur.TryGetValue(p.Symbol, out var price) ? price : null))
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

    public IReadOnlyList<LoggedPick> All() => _log.Read();

    /// <summary>A buy was right when the price rose since; a hold when it did not.</summary>
    public static PickOutcome Judge(LoggedPick pick, decimal? priceNowEur, DateOnly today)
    {
        if (pick.PriceEur is not { } then || then <= 0 || priceNowEur is not { } now) return new(pick, priceNowEur, null, null);
        var change = Math.Round((now - then) / then * 100m, 2);
        bool? wasRight = today.DayNumber - pick.Day.DayNumber < JudgeAfterDays ? null
            : pick.Action == PickAction.Buy ? change > 0 : change <= 0;
        return new(pick, now, change, wasRight);
    }
}
