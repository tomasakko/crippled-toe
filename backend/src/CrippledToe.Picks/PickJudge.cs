using CrippledToe.Portfolio.Exchanges;

namespace CrippledToe.Picks;

/// <summary>How the picks did over <paramref name="Days"/> days, before trading fees.</summary>
/// <param name="Judged">Picks old enough; <paramref name="Right"/> of them went the way they said.</param>
/// <param name="BuysChangePercent">Average result of the suggested buys, weighted by euros; null without any.</param>
/// <param name="BasketChangePercent">The same euros on the same days, half in Bitcoin and half in Ethereum.</param>
public sealed record PickScore(int Days, int Judged, int Right, decimal? BuysChangePercent, decimal? BasketChangePercent);

/// <summary>Judges picks at fixed ages, from daily prices, so a result never changes afterwards.</summary>
internal static class PickJudge
{
    public const string Bitcoin = "BTC";
    public const string Ethereum = "ETH";
    public const int WeekDays = 7;
    public const int MonthDays = 30;

    public static bool IsDue(LoggedPick pick, DateOnly today) =>
        pick.PriceEur > 0
        && ((pick.AfterWeek is null && HasPassed(pick, WeekDays, today))
            || (pick.AfterMonth is null && HasPassed(pick, MonthDays, today)));

    public static LoggedPick Judge(LoggedPick pick, IReadOnlyDictionary<string, IReadOnlyList<PricePoint>> dailyPrices, DateOnly today) =>
        pick with
        {
            AfterWeek = pick.AfterWeek ?? ResultAfter(pick, WeekDays, dailyPrices, today),
            AfterMonth = pick.AfterMonth ?? ResultAfter(pick, MonthDays, dailyPrices, today),
        };

    public static IReadOnlyList<PickScore> Scores(IReadOnlyList<LoggedPick> picks) =>
        [Score(WeekDays, picks, p => p.AfterWeek), Score(MonthDays, picks, p => p.AfterMonth)];

    /// <summary>A buy was right when the price rose; a hold when it did not.</summary>
    private static bool WasRight(PickAction action, PickResult result) =>
        action == PickAction.Buy ? result.ChangePercent > 0 : result.ChangePercent <= 0;

    private static PickScore Score(int days, IReadOnlyList<LoggedPick> picks, Func<LoggedPick, PickResult?> resultOf)
    {
        var judged = picks.Select(p => (Pick: p, Result: resultOf(p))).Where(j => j.Result is not null).ToList();
        var buys = judged
            .Where(j => j.Pick.Action == PickAction.Buy && j.Pick.SuggestedEur > 0 && j.Result!.BasketChangePercent is not null)
            .Select(j => (Eur: j.Pick.SuggestedEur, Result: j.Result!))
            .ToList();
        var euros = buys.Sum(b => b.Eur);
        decimal? Average(Func<PickResult, decimal> changeOf) =>
            euros == 0 ? null : Math.Round(buys.Sum(b => b.Eur * changeOf(b.Result)) / euros, 2);
        return new PickScore(
            days,
            judged.Count,
            judged.Count(j => WasRight(j.Pick.Action, j.Result!)),
            Average(r => r.ChangePercent),
            Average(r => r.BasketChangePercent!.Value));
    }

    /// <summary>One day later than needed, so the price used is final and not from a cached, unfinished day.</summary>
    private static bool HasPassed(LoggedPick pick, int days, DateOnly today) => pick.Day.AddDays(days) < today;

    /// <summary>Null when it's too early or a price is missing; a later call tries again.</summary>
    private static PickResult? ResultAfter(
        LoggedPick pick, int days, IReadOnlyDictionary<string, IReadOnlyList<PricePoint>> dailyPrices, DateOnly today)
    {
        if (!HasPassed(pick, days, today)) return null;
        decimal? ChangeOf(string symbol, decimal? from) =>
            from > 0 && PriceAtStartOf(pick.Day.AddDays(days), pick.Day, dailyPrices.GetValueOrDefault(symbol)) is { } to
                ? (to - from.Value) / from.Value * 100m
                : null;

        if (ChangeOf(pick.Symbol, pick.PriceEur) is not { } change) return null;
        if (pick.Basket is not { } basket) return new PickResult(Math.Round(change, 2), null);
        var basketChange = (ChangeOf(Bitcoin, basket.BtcEur) + ChangeOf(Ethereum, basket.EthEur)) / 2;
        return basketChange is { } b ? new PickResult(Math.Round(change, 2), Math.Round(b, 2)) : null;
    }

    /// <summary>The last daily close before <paramref name="day"/>, but not from before the pick was made.</summary>
    private static decimal? PriceAtStartOf(DateOnly day, DateOnly pickedOn, IReadOnlyList<PricePoint>? dailyPrices) =>
        dailyPrices?.LastOrDefault(p => DateOnly.FromDateTime(p.Time.UtcDateTime) is var d && d < day && d >= pickedOn)?.PriceEur;
}
