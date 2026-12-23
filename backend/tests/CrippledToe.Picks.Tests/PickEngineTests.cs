using CrippledToe.News;
using CrippledToe.News.Takes;
using CrippledToe.Portfolio.Exchanges;

namespace CrippledToe.Picks.Tests;

public class PickEngineTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    private static readonly MoneyRules NoBrakes = MoneyRules.Starter with { SteadyBuying = false, CoolDown = false };

    internal static CoinSignal Coin(
        string symbol,
        Sentiment? sentiment,
        int articles = 6,
        decimal held = 0,
        decimal? dayChange = null,
        decimal? weekChange = null,
        params string[] disagreements)
    {
        var list = Enumerable.Range(1, articles).Select(i => new NewsArticle
        {
            Title = $"{symbol} story {i}",
            Url = new Uri($"https://news.example/{symbol}/{i}"),
            Source = "Example",
            PublishedAt = Now,
            Coins = [symbol],
            FoundVia = ["rss:Example"],
        }).ToList();
        var take = sentiment is { } s
            ? new TakeResult(TakeState.Ready, new CoinTake($"{symbol} news in short.", s, [.. disagreements.Select(d => new Disagreement(d, [1]))], "test", Now))
            : new TakeResult(TakeState.NotConfigured);
        return new CoinSignal(
            symbol, symbol, held, held > 0,
            new CoinQuote(symbol, symbol, 10m, dayChange, weekChange, null),
            new CoinNews(symbol, symbol, Now, list, take));
    }

    [Fact]
    public void Positive_news_buys_a_share_of_the_budget_scaled_by_confidence()
    {
        var rules = NoBrakes with { BigCoinSharePercent = 50 };
        var picks = PickEngine.Suggest(rules, 0, [Coin("SOL", Sentiment.Positive), Coin("ADA", Sentiment.Positive, articles: 3)]);

        // 20% of €100 per pick: €20 at high confidence, 60% of that at medium.
        Assert.Equal([("SOL", 20m), ("ADA", 12m)], picks.Select(p => (p.Symbol, p.SuggestedEur)));
        Assert.All(picks, p => Assert.Equal(PickAction.Buy, p.Action));
        Assert.All(picks, p => Assert.False(p.IsHeld));
        Assert.Equal(PickEngine.MaxSources, picks[0].Sources.Count);
    }

    [Fact]
    public void Negative_news_holds_a_coin_you_own_and_says_not_now_for_one_you_dont()
    {
        var picks = PickEngine.Suggest(NoBrakes, 50, [Coin("ADA", Sentiment.Negative, held: 50), Coin("KAS", Sentiment.Negative)]);

        Assert.All(picks, p => Assert.Equal((PickAction.Hold, 0m), (p.Action, p.SuggestedEur)));
        Assert.All(picks, p => Assert.Contains("negative", p.RuleNote, StringComparison.Ordinal));
        Assert.Equal([("ADA", true), ("KAS", false)], picks.Select(p => (p.Symbol, p.IsHeld)));
    }

    [Fact]
    public void A_coin_you_dont_hold_always_shows_with_why_it_is_not_a_buy_now()
    {
        var picks = PickEngine.Suggest(NoBrakes, 0, [Coin("SOL", Sentiment.Negative), Coin("ADA", null)]);

        Assert.Equal("Your rules say not to add while the news is negative.", picks.Single(p => p.Symbol == "SOL").RuleNote);
        Assert.Equal("No news take, so no reason to start now.", picks.Single(p => p.Symbol == "ADA").RuleNote);
        Assert.All(picks, p => Assert.Equal((false, PickAction.Hold), (p.IsHeld, p.Action)));
    }

    [Fact]
    public void Mixed_news_gets_a_small_buy_with_the_good_and_the_bad_side_by_side()
    {
        var coin = Coin("SOL", Sentiment.Mixed);
        var take = coin.News!.Take.Take! with
        {
            Upsides = [new NewsPoint("A payments firm picked Solana.", [2])],
            Downsides = [new NewsPoint("Network fees rose sharply.", [3])],
        };
        coin = coin with { News = coin.News with { Take = new TakeResult(TakeState.Ready, take) } };

        var sol = Assert.Single(PickEngine.Suggest(NoBrakes, 0, [coin]));

        Assert.Equal((PickAction.Buy, NoBrakes.MinBuyEur), (sol.Action, sol.SuggestedEur));
        Assert.StartsWith("Mixed news: at most your smallest buy", sol.RuleNote, StringComparison.Ordinal);
        var good = Assert.Single(sol.GoodNews);
        Assert.Equal(("A payments firm picked Solana.", "SOL story 2"), (good.Point, good.Source?.Title));
        Assert.Equal("Network fees rose sharply.", Assert.Single(sol.BadNews).Point);
        Assert.Equal("Network fees rose sharply.", sol.Counterpoint);
    }

    [Fact]
    public void Cool_down_skips_a_coin_that_just_jumped()
    {
        var rules = NoBrakes with { CoolDown = true, CoolDownJumpPercent = 15 };
        var picks = PickEngine.Suggest(rules, 10, [Coin("SOL", Sentiment.Positive, held: 10, dayChange: 18)]);

        var sol = Assert.Single(picks);
        Assert.Equal(0m, sol.SuggestedEur);
        Assert.StartsWith("Cool-down", sol.RuleNote, StringComparison.Ordinal);
    }

    [Fact]
    public void Never_lets_one_coin_pass_its_max_share()
    {
        // €90 of €100 in SOL, budget €100: max 30% of €200 is €60, so SOL is already over.
        var picks = PickEngine.Suggest(NoBrakes, 100, [Coin("SOL", Sentiment.Positive, held: 90), Coin("ADA", Sentiment.Positive, held: 10)]);

        Assert.Equal(0m, picks.Single(p => p.Symbol == "SOL").SuggestedEur);
        Assert.Equal(20m, picks.Single(p => p.Symbol == "ADA").SuggestedEur);
    }

    [Fact]
    public void Splits_the_budget_between_big_and_small_coins()
    {
        // 80/20 split of €100: small coins share €20, so the second small coin gets nothing.
        var rules = NoBrakes with { MaxPerPickPercent = 100, MaxPerCoinPercent = 100 };
        var picks = PickEngine.Suggest(rules, 0, [Coin("SOL", Sentiment.Positive), Coin("ADA", Sentiment.Positive), Coin("BTC", Sentiment.Positive)]);

        Assert.Equal(80m, picks.Single(p => p.Symbol == "BTC").SuggestedEur);
        Assert.Equal(20m, picks.Where(p => p.Symbol != "BTC").Sum(p => p.SuggestedEur));
        Assert.Single(picks, p => p.SuggestedEur == 0); // the other small coin stays as an idea for later
    }

    [Fact]
    public void Total_stays_within_the_budget()
    {
        var rules = MoneyRules.RiskTaker;
        var coins = KnownCoins.All.Select(c => Coin(c.Symbol, Sentiment.Positive)).ToList();

        var picks = PickEngine.Suggest(rules, 0, coins);

        Assert.True(picks.Sum(p => p.SuggestedEur) <= rules.BudgetEur);
        Assert.All(picks.Where(p => p.Action == PickAction.Buy), p => Assert.True(p.SuggestedEur >= rules.MinBuyEur));
    }

    [Fact]
    public void A_small_signal_rounds_up_to_the_smallest_buy_or_drops()
    {
        // 20% of €100 at low confidence is €6: rounded up to the €10 smallest buy.
        var picks = PickEngine.Suggest(NoBrakes, 0, [Coin("SOL", Sentiment.Positive, articles: 1)]);
        Assert.Equal(10m, Assert.Single(picks).SuggestedEur);
        Assert.Contains("only 1 article", picks[0].Counterpoint, StringComparison.Ordinal);

        // With €5 left for small coins, there's no room for a €10 buy: the idea stays, at €0.
        var tight = NoBrakes with { BigCoinSharePercent = 95 };
        var idea = Assert.Single(PickEngine.Suggest(tight, 0, [Coin("SOL", Sentiment.Positive, articles: 1)]));
        Assert.Equal((PickAction.Hold, 0m), (idea.Action, idea.SuggestedEur));
    }

    [Fact]
    public void Steady_buying_buys_big_coins_whatever_the_news()
    {
        var picks = PickEngine.Suggest(MoneyRules.Starter, 0, [Coin("BTC", Sentiment.Negative), Coin("ETH", null)]);

        // €10 every week is €40 a month, kept under the 30% max in one coin (€30 of €100).
        Assert.Equal([30m, 30m], picks.Select(p => p.SuggestedEur));
        Assert.All(picks, p => Assert.True(p.IsSteadyBuy));
        Assert.All(picks, p => Assert.StartsWith("Steady buying", p.RuleNote, StringComparison.Ordinal));
    }

    [Fact]
    public void Buys_this_month_come_off_steady_buying()
    {
        // Steady plan is €40 a month each; €20 already went into BTC and €40 into ETH.
        var spent = new Dictionary<string, decimal> { ["BTC"] = 20m, ["ETH"] = 40m };
        var picks = PickEngine.Suggest(
            MoneyRules.Starter with { MaxPerCoinPercent = 100 }, 60, [Coin("BTC", null, held: 20), Coin("ETH", null, held: 40)], spent);

        var btc = picks.Single(p => p.Symbol == "BTC");
        Assert.Equal((20m, true), (btc.SuggestedEur, btc.IsSteadyBuy));
        Assert.Contains("You already bought €20, so €20 is left.", btc.RuleNote, StringComparison.Ordinal);
        var eth = picks.Single(p => p.Symbol == "ETH");
        Assert.Equal((PickAction.Hold, 0m), (eth.Action, eth.SuggestedEur));
        Assert.Contains("so this one is done", eth.RuleNote, StringComparison.Ordinal);
    }

    [Fact]
    public void A_monthly_steady_buy_under_a_weekly_budget_is_made_once_a_month()
    {
        var rules = MoneyRules.Starter with
        {
            BudgetPeriod = BudgetPeriod.Week,
            SteadyBuyingFrequency = BuyFrequency.Month,
            MaxPerCoinPercent = 100,
        };
        var thisMonth = new Dictionary<string, decimal> { ["BTC"] = 10m };

        // Bought last week: nothing spent from this week's budget, but this month's buy is done.
        var btc = Assert.Single(PickEngine.Suggest(rules, 10, [Coin("BTC", null, held: 10)], new Dictionary<string, decimal>(), thisMonth));

        Assert.Equal((PickAction.Hold, 0m), (btc.Action, btc.SuggestedEur));
        Assert.Contains("this month, so this one is done", btc.RuleNote, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(BudgetPeriod.Month, BuyFrequency.Week, BudgetPeriod.Month)]
    [InlineData(BudgetPeriod.Month, BuyFrequency.Month, BudgetPeriod.Month)]
    [InlineData(BudgetPeriod.Week, BuyFrequency.Week, BudgetPeriod.Week)]
    [InlineData(BudgetPeriod.Week, BuyFrequency.Month, BudgetPeriod.Month)]
    [InlineData(BudgetPeriod.None, BuyFrequency.Week, BudgetPeriod.Week)]
    [InlineData(BudgetPeriod.None, BuyFrequency.Month, BudgetPeriod.Month)]
    public void Steady_buys_count_per_month_or_week(BudgetPeriod budget, BuyFrequency frequency, BudgetPeriod expected) =>
        Assert.Equal(expected, PickEngine.SteadyWindow(MoneyRules.Starter with { BudgetPeriod = budget, SteadyBuyingFrequency = frequency }));

    [Theory]
    [InlineData(Sentiment.Positive)]
    [InlineData(Sentiment.Mixed)]
    public void A_max_per_pick_below_the_smallest_buy_suggests_nothing(Sentiment sentiment)
    {
        var sol = Assert.Single(PickEngine.Suggest(NoBrakes with { MaxPerPickPercent = 5 }, 0, [Coin("SOL", sentiment)]));

        Assert.Equal((PickAction.Hold, 0m), (sol.Action, sol.SuggestedEur));
        Assert.StartsWith("Your max per pick (€5) is below your smallest buy of €10", sol.RuleNote, StringComparison.Ordinal);
    }

    [Fact]
    public void Buys_this_month_use_up_their_part_of_the_budget()
    {
        // €20 of €100 is for small coins, and €25 already went into KAS: no room for more KAS or SOL now.
        var spent = new Dictionary<string, decimal> { ["KAS"] = 25m };
        var picks = PickEngine.Suggest(NoBrakes, 25, [Coin("KAS", Sentiment.Positive, held: 25), Coin("SOL", Sentiment.Positive)], spent);

        Assert.All(picks, p => Assert.Equal((PickAction.Hold, 0m), (p.Action, p.SuggestedEur)));
        Assert.All(picks, p => Assert.Contains("You already spent €25 of the €20 for small coins this month.", p.RuleNote, StringComparison.Ordinal));
        var sol = picks.Single(p => p.Symbol == "SOL");
        Assert.False(sol.IsHeld); // a new coin with good news stays visible as an idea for later
    }

    [Fact]
    public void Total_stays_within_what_is_left_of_the_budget()
    {
        var spent = new Dictionary<string, decimal> { ["BTC"] = 50m, ["SOL"] = 10m };
        var rules = NoBrakes with { MaxPerPickPercent = 100, MaxPerCoinPercent = 100 };
        var coins = KnownCoins.All.Select(c => Coin(c.Symbol, Sentiment.Positive)).ToList();

        var picks = PickEngine.Suggest(rules, 60, coins, spent);

        // Big coins: €80 minus €50; small coins: €20 minus €10.
        Assert.Equal(40m, picks.Sum(p => p.SuggestedEur));
    }

    [Fact]
    public void Without_a_budget_a_pick_is_a_few_smallest_buys()
    {
        var rules = NoBrakes with { BudgetPeriod = BudgetPeriod.None };
        var picks = PickEngine.Suggest(rules, 0, [Coin("SOL", Sentiment.Positive)]);

        Assert.Equal(PickEngine.NoBudgetPickMultiple * rules.MinBuyEur, Assert.Single(picks).SuggestedEur);
    }

    [Fact]
    public void Disagreement_lowers_confidence_and_is_the_counterpoint()
    {
        var picks = PickEngine.Suggest(NoBrakes, 0, [Coin("SOL", Sentiment.Positive, disagreements: "One outlet calls it a bubble.")]);

        var sol = Assert.Single(picks);
        Assert.Equal(PickConfidence.Medium, sol.Confidence);
        Assert.Equal("One outlet calls it a bubble.", sol.Counterpoint);
    }

    [Fact]
    public void A_recent_rise_is_the_counterpoint_when_sources_agree()
    {
        var picks = PickEngine.Suggest(NoBrakes, 0, [Coin("SOL", Sentiment.Positive, weekChange: 9)]);
        Assert.Equal("The price already rose 9% this week.", Assert.Single(picks).Counterpoint);
    }

    [Theory]
    [InlineData(0, 80, 30, 10, 20, "budget")]
    [InlineData(100, 101, 30, 10, 20, "big coin share")]
    [InlineData(100, 80, 0, 10, 20, "max in one coin")]
    [InlineData(100, 80, 30, 0, 20, "smallest buy")]
    [InlineData(100, 80, 30, 10, 0, "max per suggestion")]
    public void Rules_out_of_range_are_refused(int budget, int split, int maxCoin, int minBuy, int cap, string expected)
    {
        var rules = MoneyRules.Starter with
        {
            BudgetEur = budget,
            BigCoinSharePercent = split,
            MaxPerCoinPercent = maxCoin,
            MinBuyEur = minBuy,
            MaxPerPickPercent = cap,
        };
        Assert.Contains(expected, rules.Problem(), StringComparison.Ordinal);
        Assert.NotNull((MoneyRules.Starter with { BudgetEur = 0.5m }).Problem());
        Assert.Null(MoneyRules.Starter.Problem());
        Assert.Null(MoneyRules.RiskTaker.Problem());
    }
}
