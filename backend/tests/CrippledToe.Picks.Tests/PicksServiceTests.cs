using CrippledToe.Core.Storage;
using CrippledToe.News.Takes;
using CrippledToe.Portfolio;
using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace CrippledToe.Picks.Tests;

public sealed class PicksServiceTests : IDisposable
{
    // Wednesday 23 Dec: the week began on Monday 21 Dec, the month on 1 Dec.
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero));
    private readonly string _dir = Directory.CreateTempSubdirectory("picks-service-test").FullName;
    private readonly FakeWallet _wallet = new();

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private PicksService Service(MoneyRules rules, IPriceSource? prices = null) => new(
        new FixedRules(rules), _wallet, prices ?? new NoPrices(), new RisingPrices(_clock), new NoNews(_clock),
        new PickLog(new FileValueStore(new StorageOptions { DataDirectory = _dir }), _clock), _clock, NullLogger<PicksService>.Instance);

    [Fact]
    public async Task A_buy_last_week_counts_for_the_monthly_steady_buy_but_not_for_the_weekly_budget()
    {
        _wallet.Trades = [new ExchangeTrade(TradeSide.Buy, "BTC", 0.0001m, 10m, 0, _clock.GetUtcNow().AddDays(-10))];
        using var service = Service(MoneyRules.Starter with { BudgetPeriod = BudgetPeriod.Week, SteadyBuyingFrequency = BuyFrequency.Month });

        var result = await service.GetAsync();

        Assert.Equal(0m, result.SpentThisPeriodEur);
        Assert.Equal(0m, result.Picks.Single(p => p.Symbol == "BTC").SuggestedEur);
        Assert.Equal(10m, result.Picks.Single(p => p.Symbol == "ETH").SuggestedEur);
    }

    [Fact]
    public async Task Steady_buying_without_a_budget_stops_once_bought()
    {
        _wallet.Trades = [new ExchangeTrade(TradeSide.Buy, "BTC", 0.0001m, 10m, 0, _clock.GetUtcNow().AddHours(-1))];
        using var service = Service(MoneyRules.Starter with { BudgetPeriod = BudgetPeriod.None });

        var result = await service.GetAsync();

        Assert.Equal(0m, result.Picks.Single(p => p.Symbol == "BTC").SuggestedEur);
        Assert.Equal(10m, result.Picks.Single(p => p.Symbol == "ETH").SuggestedEur);
    }

    [Fact]
    public async Task A_warning_goes_away_as_soon_as_the_exchange_answers_again()
    {
        using var service = Service(MoneyRules.Starter);
        _wallet.Error = "Bitvavo is down.";
        var during = await service.GetAsync();
        _wallet.Error = null;
        var after = await service.GetAsync();

        Assert.Contains("Your Bitvavo coins could not be read (Bitvavo is down.), so they count as new.", during.Warnings);
        Assert.DoesNotContain(after.Warnings, w => w.Contains("Bitvavo is down", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Opening_the_history_judges_the_picks_that_are_due()
    {
        var log = new PickLog(new FileValueStore(new StorageOptions { DataDirectory = _dir }), _clock);
        log.Record(
            [new Pick("SOL", "Solana", false, PickAction.Buy, false, 20, null, PickConfidence.High, "", "", "", [], [], [])],
            new Dictionary<string, decimal> { ["SOL"] = 100, ["BTC"] = 100, ["ETH"] = 100 });
        _clock.Advance(TimeSpan.FromDays(8));
        using var service = Service(MoneyRules.Starter);

        var history = await service.GetHistoryAsync();

        Assert.Equal([new PickScore(7, 1, 1, 50, 50), new PickScore(30, 0, 0, null, null)], history.Scores);
        Assert.Single(history.Recent);
    }

    [Fact]
    public async Task Coins_bitvavo_does_not_sell_get_no_pick()
    {
        _wallet.Held = ["XMR"];
        using var service = Service(MoneyRules.Starter, new OnBitvavoOnly("BTC", "ETH"));

        var result = await service.GetAsync();

        Assert.Equal(["BTC", "ETH"], result.Picks.Select(p => p.Symbol).Order());
        Assert.Contains("No picks for XMR: Bitvavo doesn't sell it.", result.Warnings);
    }

    private sealed class RisingPrices(TimeProvider clock) : IPriceHistory
    {
        public Task<IReadOnlyList<PricePoint>> GetHistoryAsync(string symbol, HistoryRange range, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PricePoint>>([new(clock.GetUtcNow().AddDays(-3), 150m)]);
    }

    private sealed class FixedRules(MoneyRules rules) : IRulesStore
    {
        public MoneyRules? Read() => rules;

        public void Save(MoneyRules changed) => throw new NotSupportedException();
    }

    private sealed class FakeWallet : IPortfolioService
    {
        public IReadOnlyList<ExchangeTrade> Trades { get; set; } = [];
        public string? Error { get; set; }
        public IReadOnlyList<string> Held { get; set; } = [];

        public Task<PortfolioSnapshot> GetPortfolioAsync(CancellationToken ct) => Task.FromResult(new PortfolioSnapshot(
            "EUR", DateTimeOffset.UnixEpoch, 0, 0,
            [.. Held.Select(s => new HoldingDto(s, s, 1, 1, 0, 0, 10, 10, null, null, null, ["kraken"]))],
            [new ExchangeStatusDto("bitvavo", "Bitvavo", Error is null ? ExchangeState.Connected : ExchangeState.Error, null, Error)], []));

        public Task<TradeHistory> GetTradesAsync(DateTimeOffset from, DateTimeOffset? until, CancellationToken ct) =>
            Task.FromResult(new TradeHistory([.. Trades.Where(t => t.At >= from)], []));
    }

    private sealed class NoPrices : IPriceSource
    {
        public Task<IReadOnlyDictionary<string, CoinQuote>> GetQuotesAsync(IReadOnlyCollection<string> symbols, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<string, CoinQuote>>(new Dictionary<string, CoinQuote>());
    }

    private sealed class OnBitvavoOnly(params string[] sold) : IPriceSource
    {
        public Task<IReadOnlyDictionary<string, CoinQuote>> GetQuotesAsync(IReadOnlyCollection<string> symbols, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<string, CoinQuote>>(
                symbols.ToDictionary(s => s, s => new CoinQuote(s, s, 10m, null, null, null, IsOnBitvavo: sold.Contains(s))));
    }

    private sealed class NoNews(TimeProvider clock) : ICoinNews
    {
        public Task<CoinNews> GetAsync(string symbol, CancellationToken ct = default) =>
            Task.FromResult(new CoinNews(symbol, symbol, clock.GetUtcNow(), [], new TakeResult(TakeState.NoNews)));

        public Task<CoinNews> RefreshAsync(string symbol, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
