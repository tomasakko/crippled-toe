using System.IO.Compression;
using CrippledToe.Portfolio.Exchanges;
using CrippledToe.Portfolio.Years;
using Microsoft.Extensions.Time.Testing;

namespace CrippledToe.Portfolio.Tests;

public sealed class WalletYearsTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2027, 1, 5, 12, 0, 0, TimeSpan.Zero));
    private readonly FakeTrades _portfolio = new();
    private readonly FixedHistory _history = new();
    private readonly WalletYears _years;

    public WalletYearsTests()
    {
        _clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(1), "test", "test"));
        _years = new WalletYears(_portfolio, [], _history, _clock);
    }

    private static DateTimeOffset On(int month, int day) => new(2026, month, day, 9, 0, 0, TimeSpan.Zero);

    private static WalletDay Saved(int year, int month, int day, decimal total) => new(
        new DateOnly(year, month, day), new DateTimeOffset(year, month, day, 0, 5, 0, TimeSpan.FromHours(1)), total, 5, [new WalletDayCoin("BTC", 0.1m, total * 10, total - 5)], ["bitvavo"]);

    [Fact]
    public async Task A_year_runs_from_local_midnight_with_totals_per_coin()
    {
        _portfolio.Trades =
        [
            new(TradeSide.Sell, "BTC", 0.001m, 90m, 0.2m, On(6, 1)),
            new(TradeSide.Buy, "ETH", 0.01m, 30m, null, On(5, 1)),
            new(TradeSide.Buy, "BTC", 0.003m, 250m, 0.5m, On(4, 1)),
            new(TradeSide.Buy, "BTC", 0.001m, 70m, 0.1m, On(3, 1)),
        ];

        var year = await _years.GetAsync(2026, CancellationToken.None);

        Assert.Equal((new DateTimeOffset(2025, 12, 31, 23, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 12, 31, 23, 0, 0, TimeSpan.Zero)), Assert.Single(_portfolio.Asked));
        Assert.Equal([new CoinYear("BTC", 0.004m, 320m, 0.001m, 90m), new CoinYear("ETH", 0.01m, 30m, 0, 0)], year.Coins);
        Assert.Equal((80_000m, 350m, 90m, 0.8m), (year.Coins[0].AverageBuyPriceEur, year.SpentEur, year.ReceivedEur, year.FeesEur));
    }

    [Fact]
    public async Task The_wallet_at_the_end_is_the_first_of_january_after_it()
    {
        _history.Days = [Saved(2025, 12, 31, 1), Saved(2026, 1, 1, 100), Saved(2026, 12, 31, 190), Saved(2027, 1, 1, 200), Saved(2027, 1, 2, 300)];

        var year = await _years.GetAsync(2026, CancellationToken.None);
        var earlier = await _years.GetAsync(2024, CancellationToken.None);

        Assert.Equal((100m, 200m), (year.Start!.TotalEur, year.End!.TotalEur));
        Assert.Equal((null, null), (earlier.Start, earlier.End));
    }

    [Fact]
    public async Task Trades_are_read_once_unless_something_was_missing()
    {
        await _years.GetAsync(2026, CancellationToken.None);
        await _years.GetAsync(2026, CancellationToken.None);
        Assert.Single(_portfolio.Asked);

        _portfolio.Warnings = ["Kraken could not be read."];
        await _years.GetAsync(2025, CancellationToken.None);
        await _years.GetAsync(2025, CancellationToken.None);
        Assert.Equal(3, _portfolio.Asked.Count);
    }

    [Fact]
    public async Task The_export_holds_every_trade_as_text_and_numbers()
    {
        _portfolio.Trades = [new(TradeSide.Buy, "=1+1", 0.0025m, 200.5m, null, On(3, 1), "Bitvavo\u0001 & <co>")];
        _portfolio.Warnings = ["Kraken could not be read."];
        _history.Days = [Saved(2026, 1, 1, 100)];

        var sheets = ReadSheets(WalletYearExport.ToWorkbook(await _years.GetAsync(2026, CancellationToken.None), _clock.LocalTimeZone));

        Assert.Equal(4, sheets.Count);
        Assert.Contains("Incomplete: Kraken could not be read.", sheets[0], StringComparison.Ordinal);
        Assert.Contains("The wallet at the very end of the year was not saved", sheets[0], StringComparison.Ordinal);
        Assert.DoesNotContain("The wallet on 1 January was not saved", sheets[0], StringComparison.Ordinal);
        Assert.Contains("<is><t>=1+1</t></is>", sheets[2], StringComparison.Ordinal);
        Assert.Contains("<t>Bitvavo &amp; &lt;co&gt;</t>", sheets[2], StringComparison.Ordinal);
        Assert.Contains("<v>200.5</v>", sheets[2], StringComparison.Ordinal);
        Assert.Contains("<v>100</v>", sheets[3], StringComparison.Ordinal);
    }

    private static List<string> ReadSheets(byte[] workbook)
    {
        using var zip = new ZipArchive(new MemoryStream(workbook));
        return [.. zip.Entries.Where(e => e.FullName.StartsWith("xl/worksheets/", StringComparison.Ordinal)).Select(e =>
        {
            using var reader = new StreamReader(e.Open());
            return reader.ReadToEnd();
        })];
    }

    private sealed class FakeTrades : IPortfolioService
    {
        public IReadOnlyList<ExchangeTrade> Trades { get; set; } = [];
        public IReadOnlyList<string> Warnings { get; set; } = [];
        public List<(DateTimeOffset From, DateTimeOffset? Until)> Asked { get; } = [];

        public Task<PortfolioSnapshot> GetPortfolioAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<TradeHistory> GetTradesAsync(DateTimeOffset from, DateTimeOffset? until, CancellationToken ct)
        {
            Asked.Add((from, until));
            return Task.FromResult(new TradeHistory(Trades, Warnings));
        }
    }

    private sealed class FixedHistory : IWalletHistory
    {
        public IReadOnlyList<WalletDay> Days { get; set; } = [];

        public IReadOnlyList<WalletDay> All() => Days;

        public bool Has(DateOnly day) => throw new NotSupportedException();

        public void Add(WalletDay day) => throw new NotSupportedException();
    }
}
