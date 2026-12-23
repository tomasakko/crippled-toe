using CrippledToe.Core.Storage;
using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Time.Testing;

namespace CrippledToe.Picks.Tests;

public sealed class PickLogTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("picks-test").FullName;
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero));

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private PickLog Log() => new(new FileValueStore(new StorageOptions { DataDirectory = _dir }), _clock);

    private static Pick Buy(string symbol, decimal eur) =>
        new(symbol, symbol, false, PickAction.Buy, false, eur, null, PickConfidence.High, "", "", "", [], [], []);

    [Fact]
    public void Logs_the_first_pick_per_coin_per_day()
    {
        var log = Log();
        log.Record([Buy("SOL", 20)], new Dictionary<string, decimal> { ["SOL"] = 100 });
        log.Record([Buy("SOL", 30), Buy("ADA", 10)], new Dictionary<string, decimal> { ["SOL"] = 105 });
        _clock.Advance(TimeSpan.FromDays(1));
        log.Record([Buy("SOL", 15)], new Dictionary<string, decimal>());

        Assert.Equal(
            [("SOL", 20m, (decimal?)100m), ("ADA", 10m, null), ("SOL", 15m, null)],
            Log().All().Select(p => (p.Symbol, p.SuggestedEur, p.PriceEur)));
    }

    private static readonly DateTimeOffset PickedAt = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    /// <summary>Daily closes from the day of the pick on.</summary>
    private static IReadOnlyList<PricePoint> Closes(params decimal[] closes) =>
        [.. closes.Select((price, i) => new PricePoint(new DateTimeOffset(PickedAt.Date.AddDays(i), TimeSpan.Zero), price))];

    private static Dictionary<string, IReadOnlyList<PricePoint>> Prices(params decimal[] sol) => new()
    {
        ["SOL"] = Closes(sol),
        ["BTC"] = Closes([.. Enumerable.Repeat(110m, 40)]),
        ["ETH"] = Closes([.. Enumerable.Repeat(120m, 40)]),
    };

    private static readonly Dictionary<string, decimal> StartPrices = new() { ["SOL"] = 100, ["BTC"] = 100, ["ETH"] = 100 };

    [Fact]
    public void A_result_is_fixed_after_a_week_and_never_flips()
    {
        var log = Log();
        log.Record([Buy("SOL", 20)], StartPrices);
        _clock.Advance(TimeSpan.FromDays(7));
        Assert.Empty(log.CoinsToJudge());

        _clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(["BTC", "ETH", "SOL"], log.CoinsToJudge().Order());
        log.Judge(Prices(101, 102, 103, 104, 105, 106, 130, 50)); // the 7th close opens day 7
        Assert.Empty(log.CoinsToJudge());
        log.Judge(Prices(1, 1, 1, 1, 1, 1, 1, 1));

        var pick = Assert.Single(Log().All());
        Assert.Equal(new PickResult(30, 15), pick.AfterWeek);
        Assert.Null(pick.AfterMonth);
    }

    [Fact]
    public void A_missing_price_leaves_the_pick_for_a_next_time()
    {
        var log = Log();
        log.Record([Buy("SOL", 20)], StartPrices);
        _clock.Advance(TimeSpan.FromDays(8));
        var withoutBitcoin = Prices(101, 102, 103, 104, 105, 106, 130);
        withoutBitcoin.Remove("BTC");

        log.Judge(withoutBitcoin);
        Assert.Null(Assert.Single(log.All()).AfterWeek);
        Assert.NotEmpty(log.CoinsToJudge());
    }

    [Fact]
    public void A_pick_logged_before_the_comparison_existed_is_still_judged()
    {
        var log = Log();
        log.Record([Buy("SOL", 20)], new Dictionary<string, decimal> { ["SOL"] = 100 });
        _clock.Advance(TimeSpan.FromDays(31));

        log.Judge(Prices([.. Enumerable.Repeat(90m, 40)]));

        var pick = Assert.Single(log.All());
        Assert.Equal((new PickResult(-10, null), new PickResult(-10, null)), (pick.AfterWeek, pick.AfterMonth));
    }

    [Fact]
    public void The_score_weighs_buys_by_euros_and_counts_holds_as_right_when_the_price_fell()
    {
        var day = new DateOnly(2026, 12, 1);
        List<LoggedPick> picks =
        [
            new(day, "SOL", PickAction.Buy, 30, 100, AfterWeek: new PickResult(10, 4)),
            new(day, "ADA", PickAction.Buy, 10, 100, AfterWeek: new PickResult(-10, 4)),
            new(day, "KAS", PickAction.Hold, 0, 100, AfterWeek: new PickResult(-5, 4)),
            new(day, "XRP", PickAction.Buy, 10, 100),
        ];

        Assert.Equal([new PickScore(7, 3, 2, 5, 4), new PickScore(30, 0, 0, null, null)], PickJudge.Scores(picks));
    }
}
