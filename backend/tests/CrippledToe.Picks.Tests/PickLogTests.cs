using CrippledToe.Core;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace CrippledToe.Picks.Tests;

public sealed class PickLogTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("picks-test").FullName;
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero));

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private PickLog Log() => new(Options.Create(new StorageOptions { DataDirectory = _dir }), _clock);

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

    [Fact]
    public void Judges_a_pick_after_a_week()
    {
        var day = new DateOnly(2026, 12, 1);
        var buy = new LoggedPick(day, "SOL", PickAction.Buy, 20, 100);
        var hold = buy with { Action = PickAction.Hold };

        Assert.Null(PickLog.Judge(buy, 120, day.AddDays(3)).WasRight);
        Assert.Equal(20m, PickLog.Judge(buy, 120, day.AddDays(7)).ChangePercent);
        Assert.True(PickLog.Judge(buy, 120, day.AddDays(7)).WasRight);
        Assert.False(PickLog.Judge(hold, 120, day.AddDays(7)).WasRight);
        Assert.Null(PickLog.Judge(buy with { PriceEur = null }, 120, day.AddDays(7)).WasRight);
    }
}
