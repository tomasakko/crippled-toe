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

    private PicksService Service(MoneyRules rules) => new(
        new FixedRules(rules), _wallet, new NoPrices(), new NoNews(_clock),
        new PickLog(new FileValueStore(new StorageOptions { DataDirectory = _dir }), _clock), _clock, NullLogger<PicksService>.Instance);

    [Fact]
    public async Task A_buy_last_week_counts_for_the_monthly_steady_buy_but_not_for_the_weekly_budget()
    {
        _wallet.Buys = [new ExchangeBuy("BTC", 10m, _clock.GetUtcNow().AddDays(-10))];
        using var service = Service(MoneyRules.Starter with { BudgetPeriod = BudgetPeriod.Week, SteadyBuyingFrequency = BuyFrequency.Month });

        var result = await service.GetAsync();

        Assert.Equal(0m, result.SpentThisPeriodEur);
        Assert.Equal(0m, result.Picks.Single(p => p.Symbol == "BTC").SuggestedEur);
        Assert.Equal(10m, result.Picks.Single(p => p.Symbol == "ETH").SuggestedEur);
    }

    [Fact]
    public async Task Steady_buying_without_a_budget_stops_once_bought()
    {
        _wallet.Buys = [new ExchangeBuy("BTC", 10m, _clock.GetUtcNow().AddHours(-1))];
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

    private sealed class FixedRules(MoneyRules rules) : IRulesStore
    {
        public MoneyRules? Read() => rules;

        public void Save(MoneyRules changed) => throw new NotSupportedException();
    }

    private sealed class FakeWallet : IPortfolioService
    {
        public IReadOnlyList<ExchangeBuy> Buys { get; set; } = [];
        public string? Error { get; set; }

        public Task<PortfolioSnapshot> GetPortfolioAsync(CancellationToken ct) => Task.FromResult(new PortfolioSnapshot(
            "EUR", DateTimeOffset.UnixEpoch, 0, 0, [],
            [new ExchangeStatusDto("bitvavo", "Bitvavo", Error is null ? ExchangeState.Connected : ExchangeState.Error, null, Error)], []));

        public Task<BuyHistory> GetBuysAsync(DateTimeOffset since, CancellationToken ct) =>
            Task.FromResult(new BuyHistory([.. Buys.Where(b => b.At >= since)], []));
    }

    private sealed class NoPrices : IPriceSource
    {
        public Task<IReadOnlyDictionary<string, CoinQuote>> GetQuotesAsync(IReadOnlyCollection<string> symbols, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<string, CoinQuote>>(new Dictionary<string, CoinQuote>());
    }

    private sealed class NoNews(TimeProvider clock) : ICoinNews
    {
        public Task<CoinNews> GetAsync(string symbol, CancellationToken ct = default) =>
            Task.FromResult(new CoinNews(symbol, symbol, clock.GetUtcNow(), [], new TakeResult(TakeState.NoNews)));

        public Task<CoinNews> RefreshAsync(string symbol, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
