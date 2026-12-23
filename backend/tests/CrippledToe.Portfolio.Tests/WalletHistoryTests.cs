using CrippledToe.Core.Storage;
using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace CrippledToe.Portfolio.Tests;

public sealed class WalletHistoryTests : IDisposable
{
    // 23:30 UTC on 31 December is already 1 January in Amsterdam.
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 31, 23, 30, 0, TimeSpan.Zero));
    private readonly string _dir = FakeBitvavo.TempDirectory();
    private readonly FakeWallet _wallet = new();

    public WalletHistoryTests() => _clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(1), "test", "test"));

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private WalletHistory History() => new(new FileValueStore(new StorageOptions { DataDirectory = _dir }));

    private async Task<IReadOnlyList<WalletDay>> RecordAsync()
    {
        using var recorder = new WalletRecorder(_wallet, History(), _clock, NullLogger<WalletRecorder>.Instance);
        await recorder.RunOnceAsync(CancellationToken.None);
        return History().All();
    }

    [Fact]
    public async Task The_first_reading_of_a_local_day_is_kept()
    {
        await RecordAsync();
        _wallet.Price = 200;
        _clock.Advance(TimeSpan.FromHours(1));
        await RecordAsync();
        _clock.Advance(TimeSpan.FromDays(1));
        var days = await RecordAsync();

        Assert.Equal([(new DateOnly(2027, 1, 1), 210m), (new DateOnly(2027, 1, 2), 410m)], days.Select(d => (d.Day, d.TotalEur)));
        Assert.Equal([new WalletDayCoin("BTC", 2, 100, 200)], days[0].Coins);
        Assert.Equal((10m, "bitvavo"), (days[0].CashEur, Assert.Single(days[0].Sources)));
    }

    [Theory]
    [InlineData("bitvavo", ExchangeState.Error)]
    [InlineData("bitvavo", ExchangeState.NotConfigured)]
    [InlineData("demo", ExchangeState.Connected)]
    public async Task An_unread_exchange_or_the_demo_wallet_is_not_saved(string id, ExchangeState state)
    {
        _wallet.Exchange = new ExchangeStatusDto(id, id, state, null, null);

        Assert.Empty(await RecordAsync());
    }

    [Fact]
    public async Task A_day_without_prices_is_tried_again_later()
    {
        _wallet.Price = null;
        Assert.Empty(await RecordAsync());

        _wallet.Price = 100;
        Assert.Single(await RecordAsync());
    }

    [Fact]
    public async Task A_coin_that_lost_its_price_is_waited_for_until_noon()
    {
        await RecordAsync();
        _wallet.Price = null;
        _wallet.OtherCoin = new HoldingDto("ETH", "Ethereum", 1, 1, 0, 0, 50, 50, null, null, null, ["bitvavo"]);
        _clock.Advance(TimeSpan.FromDays(1));
        Assert.Single(await RecordAsync());

        _clock.Advance(TimeSpan.FromHours(12));
        Assert.Equal(2, (await RecordAsync()).Count);
    }

    private sealed class FakeWallet : IPortfolioService
    {
        public decimal? Price { get; set; } = 100;
        public HoldingDto? OtherCoin { get; set; }
        public ExchangeStatusDto Exchange { get; set; } = new("bitvavo", "Bitvavo", ExchangeState.Connected, null, null);

        public Task<PortfolioSnapshot> GetPortfolioAsync(CancellationToken ct) => Task.FromResult(new PortfolioSnapshot(
            "EUR", DateTimeOffset.UnixEpoch, (Price ?? 0) * 2 + 10, 10,
            [new HoldingDto("BTC", "Bitcoin", 2, 2, 0, 0, Price, Price * 2, null, null, null, ["bitvavo"]), .. OtherCoin is null ? [] : new[] { OtherCoin }], [Exchange], []));

        public Task<TradeHistory> GetTradesAsync(DateTimeOffset from, DateTimeOffset? until, CancellationToken ct) => throw new NotSupportedException();
    }
}
