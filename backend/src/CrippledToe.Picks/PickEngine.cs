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

    /// <param name="coinsValueEur">What all coins held are worth now.</param>
    /// <param name="spentEur">Euros already spent per coin this budget period; it comes off the budget and its pools.</param>
    /// <param name="steadySpentEur">Euros already spent per coin in the <see cref="SteadyWindow"/>; the same as <paramref name="spentEur"/> when left out.</param>
    public static IReadOnlyList<Pick> Suggest(
        MoneyRules rules,
        decimal coinsValueEur,
        IReadOnlyList<CoinSignal> coins,
        IReadOnlyDictionary<string, decimal>? spentEur = null,
        IReadOnlyDictionary<string, decimal>? steadySpentEur = null)
    {
        spentEur ??= new Dictionary<string, decimal>();
        steadySpentEur ??= spentEur;
        var budget = rules.HasBudget ? rules.BudgetEur : (decimal?)null;
        var spentBig = spentEur.Where(s => BigCoins.Contains(s.Key)).Sum(s => s.Value);
        var spentSmall = spentEur.Values.Sum() - spentBig;
        var pools = new Dictionary<bool, Pool>
        {
            [true] = new(budget * rules.BigCoinSharePercent / 100m, spentBig),
            [false] = new(budget * (100 - rules.BigCoinSharePercent) / 100m, spentSmall),
        };
        var budgetLeft = budget is { } b ? Math.Max(0, b - spentBig - spentSmall) : (decimal?)null;

        var drafts = coins.Select(c => Draft(rules, budget, budgetLeft, coinsValueEur, steadySpentEur.GetValueOrDefault(c.Symbol), c))
            .OrderByDescending(d => d.Wanted > 0)
            .ThenByDescending(d => d.Confidence)
            .ThenByDescending(d => d.Signal.IsHeld)
            .ThenByDescending(d => d.Wanted)
            .ToList();

        var picks = new List<Pick>();
        foreach (var draft in drafts)
        {
            var isBig = BigCoins.Contains(draft.Signal.Symbol);
            var pool = pools[isBig];
            var amount = Allocate(rules, draft, pool, isBig);
            pool.Used += amount;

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
                Sources(draft.Signal.News),
                Points(draft.Take?.Upsides, draft.Signal.News),
                Points(draft.Take?.Downsides, draft.Signal.News)));
        }
        return [.. picks.OrderByDescending(p => p.IsHeld).ThenByDescending(p => p.SuggestedEur)];
    }

    /// <summary>
    /// The period one round of steady buys covers: a month of weekly buys at once for a monthly budget, else the
    /// buying frequency itself (a monthly buy under a weekly budget is still made once a month).
    /// </summary>
    internal static BudgetPeriod SteadyWindow(MoneyRules rules) =>
        rules is { BudgetPeriod: not BudgetPeriod.Month, SteadyBuyingFrequency: BuyFrequency.Week } ? BudgetPeriod.Week : BudgetPeriod.Month;

    /// <summary>The share of the budget for big or small coins: <see cref="Size"/> is null without a budget.</summary>
    private sealed class Pool(decimal? size, decimal spent)
    {
        public decimal? Size { get; } = size;

        public decimal Spent { get; } = spent;

        /// <summary>Suggested so far in this run.</summary>
        public decimal Used { get; set; }

        public decimal? Left => Size is { } s ? Math.Max(0, s - Spent - Used) : null;
    }

    private sealed record DraftPick(
        CoinSignal Signal, CoinTake? Take, PickConfidence Confidence, decimal Wanted, bool IsSteady, decimal? Room, List<string> Notes);

    private static DraftPick Draft(
        MoneyRules rules, decimal? budget, decimal? budgetLeft, decimal coinsValueEur, decimal steadySpent, CoinSignal coin)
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
                ? $"Up to {rules.MaxPerPickPercent}% of your {Money(total)} a {PeriodWord(rules.BudgetPeriod)} per pick, scaled by confidence."
                : $"Up to {NoBudgetPickMultiple} smallest buys per pick, scaled by confidence.");
        }
        else if (take?.Sentiment == Sentiment.Negative)
        {
            notes.Add("Your rules say not to add while the news is negative.");
        }
        else if (take is not null)
        {
            wanted = rules.MinBuyEur;
            notes.Add($"Mixed news: at most your smallest buy of {Money(rules.MinBuyEur)}. Weigh the good and the bad news yourself.");
        }
        else
        {
            notes.Add($"No news take, so no reason to {(coin.IsHeld ? "add" : "start now")}.");
        }

        if (wanted > 0 && perPickCap < rules.MinBuyEur)
        {
            wanted = 0;
            notes.Clear();
            notes.Add($"Your max per pick ({Money(perPickCap)}) is below your smallest buy of {Money(rules.MinBuyEur)}, so there is nothing to suggest.");
        }

        if (rules.SteadyBuying && BigCoins.Contains(coin.Symbol))
        {
            var window = SteadyWindow(rules);
            var buys = window == BudgetPeriod.Month && rules.SteadyBuyingFrequency == BuyFrequency.Week ? WeeksPerMonth : 1;
            var steadyPlan = rules.MinBuyEur * buys;
            var steady = Math.Max(0, steadyPlan - steadySpent);
            var every = rules.SteadyBuyingFrequency == BuyFrequency.Week ? "week" : "month";
            var plan = buys > 1
                ? $"Steady buying: {Money(rules.MinBuyEur)} every {every} ({Money(steadyPlan)} this month), whatever the news."
                : $"Steady buying: {Money(steadyPlan)} every {every}, whatever the news.";
            if (steady > wanted)
            {
                wanted = steady;
                isSteady = true;
                notes.Clear();
                notes.Add(steadySpent > 0 ? $"{plan} You already bought {Money(steadySpent)}, so {Money(steady)} is left." : plan);
            }
            else if (steadySpent >= steadyPlan && wanted == 0)
            {
                notes.Add($"{plan} You already bought {Money(steadySpent)} this {PeriodWord(window)}, so this one is done.");
            }
        }

        if (wanted > 0 && rules.CoolDown && coin.Quote?.Change1DPercent is { } dayChange && dayChange >= rules.CoolDownJumpPercent)
        {
            wanted = 0;
            notes.Clear();
            notes.Add($"Cool-down: up {dayChange:0}% in a day, and your rule says wait a day after +{rules.CoolDownJumpPercent}%.");
        }

        // Max per coin, measured against the money in coins plus what is left of this period's budget.
        var investedPlusBudget = coinsValueEur + (budgetLeft ?? 0);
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

    private static decimal Allocate(MoneyRules rules, DraftPick draft, Pool pool, bool isBig)
    {
        if (draft.Wanted <= 0) return 0;
        var amount = draft.Wanted;
        var poolLeft = pool.Left;
        if (poolLeft is { } left && left < amount)
        {
            amount = left;
            var kind = isBig ? "big" : "small";
            var share = isBig ? rules.BigCoinSharePercent : 100 - rules.BigCoinSharePercent;
            draft.Notes.Add(pool.Spent > 0 && pool.Size is { } size
                ? $"You already spent {Money(pool.Spent)} of the {Money(size)} for {kind} coins this {PeriodWord(rules.BudgetPeriod)}."
                : $"Limited by the {share}% of your budget for {kind} coins.");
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
        if (draft.Take is { Sentiment: Sentiment.Mixed, Downsides: [var downside, ..] }) return downside.Point;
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

    /// <summary>Good or bad points from the take, each linked to the first article it names.</summary>
    private static IReadOnlyList<PickPoint> Points(IReadOnlyList<NewsPoint>? points, CoinNews? news) =>
    [
        .. (points ?? []).Select(p => new PickPoint(
            p.Point,
            p.ArticleNumbers is [var n, ..] && news?.Articles.ElementAtOrDefault(n - 1) is { } a ? new PickSource(a.Title, a.Source, a.Url) : null)),
    ];

    private static IReadOnlyList<PickSource> Sources(CoinNews? news) =>
        [.. (news?.Articles ?? []).Take(MaxSources).Select(a => new PickSource(a.Title, a.Source, a.Url))];

    private static string PeriodWord(BudgetPeriod period) => period == BudgetPeriod.Week ? "week" : "month";

    internal static string Money(decimal eur) => "€" + eur.ToString("#,0.##", Euro);
}
