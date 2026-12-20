using System.Globalization;
using CrippledToe.News;
using CrippledToe.News.Takes;
using CrippledToe.Portfolio.Exchanges;

namespace CrippledToe.Picks;

/// <summary>What the engine knows about one coin: what you hold, its price moves and its news take.</summary>
internal sealed record CoinSignal(string Symbol, string Name, decimal HeldValueEur, bool IsHeld, CoinQuote? Quote, CoinNews? News);

/// <summary>
/// Turns news takes into euro amounts that always stay within the user's money rules. Pure, so every rule is tested.
/// </summary>
internal static class PickEngine
{
    public static readonly IReadOnlySet<string> BigCoins = new HashSet<string>(StringComparer.Ordinal) { "BTC", "ETH" };

    /// <summary>Without a budget, one pick is at most this many smallest buys.</summary>
    public const int NoBudgetPickMultiple = 5;

    public const int MaxSources = 3;
    public const decimal RecentRisePercent = 5m;

    private const int WeeksPerMonth = 4;
    private static readonly CultureInfo Euro = CultureInfo.GetCultureInfo("nl-NL");

    public static IReadOnlyList<Pick> Suggest(MoneyRules rules, decimal coinsValueEur, IReadOnlyList<CoinSignal> coins)
    {
        var budget = rules.HasBudget ? rules.BudgetEur : (decimal?)null;
        var pools = new Dictionary<bool, decimal?>
        {
            [true] = budget * rules.BigCoinSharePercent / 100m,
            [false] = budget * (100 - rules.BigCoinSharePercent) / 100m,
        };

        var drafts = coins.Select(c => Draft(rules, budget, coinsValueEur, c))
            .OrderByDescending(d => d.Wanted > 0)
            .ThenByDescending(d => d.Confidence)
            .ThenByDescending(d => d.Signal.IsHeld)
            .ThenByDescending(d => d.Wanted)
            .ToList();

        var picks = new List<Pick>();
        foreach (var draft in drafts)
        {
            var isBig = BigCoins.Contains(draft.Signal.Symbol);
            var amount = Allocate(rules, draft, pools[isBig], isBig);
            if (pools[isBig] is { } left) pools[isBig] = left - amount;
            if (amount == 0 && !draft.Signal.IsHeld) continue; // a "Start with" idea only shows when it suggests a buy

            picks.Add(new Pick(
                draft.Signal.Symbol,
                draft.Signal.Name,
                draft.Signal.IsHeld,
                amount > 0 ? PickAction.Buy : PickAction.Hold,
                draft.IsSteady && amount > 0,
                amount,
                draft.Take?.Sentiment,
                draft.Confidence,
                Reason(draft.Signal.News),
                string.Join(" ", draft.Notes),
                Counterpoint(draft),
                Sources(draft.Signal.News)));
        }
        return [.. picks.OrderByDescending(p => p.IsHeld).ThenByDescending(p => p.SuggestedEur)];
    }

    private sealed record DraftPick(
        CoinSignal Signal, CoinTake? Take, PickConfidence Confidence, decimal Wanted, bool IsSteady, decimal? Room, List<string> Notes);

    private static DraftPick Draft(MoneyRules rules, decimal? budget, decimal coinsValueEur, CoinSignal coin)
    {
        var take = coin.News?.Take is { State: TakeState.Ready, Take: { } t } ? t : null;
        var articleCount = coin.News?.Articles.Count ?? 0;
        var confidence = ConfidenceOf(articleCount, take);
        var notes = new List<string>();
        var perPickCap = budget is { } b ? b * rules.MaxPerPickPercent / 100m : rules.MinBuyEur * NoBudgetPickMultiple;

        var wanted = 0m;
        var isSteady = false;
        if (take?.Sentiment == Sentiment.Positive)
        {
            wanted = perPickCap * Weight(confidence);
            notes.Add(budget is { } total
                ? $"Up to {rules.MaxPerPickPercent}% of your {Money(total)} a {PeriodWord(rules)} per pick, scaled by confidence."
                : $"Up to {NoBudgetPickMultiple} smallest buys per pick, scaled by confidence.");
        }
        else if (take?.Sentiment == Sentiment.Negative)
        {
            notes.Add("Your rules say not to add while the news is negative.");
        }
        else if (coin.IsHeld)
        {
            notes.Add(take is null ? "No news take, so no reason to add." : "Mixed news, no clear reason to add.");
        }

        if (rules.SteadyBuying && BigCoins.Contains(coin.Symbol))
        {
            var buys = rules is { BudgetPeriod: BudgetPeriod.Month, SteadyBuyingFrequency: BuyFrequency.Week } ? WeeksPerMonth : 1;
            var steady = rules.MinBuyEur * buys;
            if (steady > wanted)
            {
                wanted = steady;
                isSteady = true;
                notes.Clear();
                var every = rules.SteadyBuyingFrequency == BuyFrequency.Week ? "week" : "month";
                notes.Add(buys > 1
                    ? $"Steady buying: {Money(rules.MinBuyEur)} every {every} ({Money(steady)} this month), whatever the news."
                    : $"Steady buying: {Money(steady)} every {every}, whatever the news.");
            }
        }

        if (wanted > 0 && rules.CoolDown && coin.Quote?.Change1DPercent is { } dayChange && dayChange >= rules.CoolDownJumpPercent)
        {
            wanted = 0;
            notes.Clear();
            notes.Add($"Cool-down: up {dayChange:0}% in a day, and your rule says wait a day after +{rules.CoolDownJumpPercent}%.");
        }

        // Max per coin, measured against the money in coins plus this period's budget.
        var investedPlusBudget = coinsValueEur + (budget ?? 0);
        decimal? room = investedPlusBudget > 0 ? Math.Max(0, investedPlusBudget * rules.MaxPerCoinPercent / 100m - coin.HeldValueEur) : null;
        if (wanted > 0 && room is { } r && r < wanted)
        {
            wanted = r;
            notes.Add(r < rules.MinBuyEur
                ? $"You already have about your max of {rules.MaxPerCoinPercent}% in {coin.Symbol}."
                : $"Kept under your max of {rules.MaxPerCoinPercent}% in one coin.");
        }

        return new DraftPick(coin, take, confidence, wanted, isSteady, room, notes);
    }

    private static decimal Allocate(MoneyRules rules, DraftPick draft, decimal? poolLeft, bool isBig)
    {
        if (draft.Wanted <= 0) return 0;
        var amount = draft.Wanted;
        if (poolLeft is { } pool && pool < amount)
        {
            amount = Math.Max(0, pool);
            draft.Notes.Add($"Limited by the {(isBig ? rules.BigCoinSharePercent : 100 - rules.BigCoinSharePercent)}% of your budget for {(isBig ? "big" : "small")} coins.");
        }

        amount = Math.Floor(amount);
        if (amount >= rules.MinBuyEur) return amount;

        // Round a small but real signal up to the smallest buy, if every limit leaves room for it.
        var fits = (poolLeft ?? decimal.MaxValue) >= rules.MinBuyEur && (draft.Room ?? decimal.MaxValue) >= rules.MinBuyEur;
        if (fits) return rules.MinBuyEur;
        draft.Notes.Add($"That is below your smallest buy of {Money(rules.MinBuyEur)}.");
        return 0;
    }

    private static PickConfidence ConfidenceOf(int articleCount, CoinTake? take)
    {
        if (take is null) return PickConfidence.Low;
        var level = articleCount switch
        {
            >= 6 => PickConfidence.High,
            >= 3 => PickConfidence.Medium,
            _ => PickConfidence.Low,
        };
        // Sources that disagree make the signal less sure.
        return take.Disagreements.Count > 0 && level > PickConfidence.Low ? level - 1 : level;
    }

    private static decimal Weight(PickConfidence confidence) => confidence switch
    {
        PickConfidence.High => 1m,
        PickConfidence.Medium => 0.6m,
        _ => 0.3m,
    };

    private static string Reason(CoinNews? news) => news?.Take switch
    {
        { State: TakeState.Ready, Take: { } take } => take.Summary,
        { State: TakeState.NotConfigured } => "No AI take yet: add an Anthropic key on the backend to read the news.",
        { State: TakeState.NoNews } => "No recent news found for this coin.",
        _ => "The news take failed this time; it is tried again soon.",
    };

    private static string Counterpoint(DraftPick draft)
    {
        if (draft.Take?.Disagreements is [var first, ..]) return first.Point;
        var weekChange = draft.Signal.Quote?.Change1WPercent;
        var articles = draft.Signal.News?.Articles.Count ?? 0;
        return draft.Take?.Sentiment switch
        {
            Sentiment.Positive when weekChange >= RecentRisePercent => $"The price already rose {weekChange:0}% this week.",
            Sentiment.Positive when draft.Confidence == PickConfidence.Low =>
                $"The signal is weak, based on only {articles} {(articles == 1 ? "article" : "articles")}.",
            Sentiment.Positive => "No source disagreed, but crypto news can turn quickly.",
            Sentiment.Negative => "Bad news is often already in the price.",
            _ => "No clear signal either way.",
        };
    }

    private static IReadOnlyList<PickSource> Sources(CoinNews? news) =>
        [.. (news?.Articles ?? []).Take(MaxSources).Select(a => new PickSource(a.Title, a.Source, a.Url))];

    private static string PeriodWord(MoneyRules rules) => rules.BudgetPeriod == BudgetPeriod.Week ? "week" : "month";

    private static string Money(decimal eur) => "€" + eur.ToString("#,0.##", Euro);
}
