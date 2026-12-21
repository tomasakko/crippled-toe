using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.DependencyInjection;

namespace CrippledToe.Portfolio.Tests;

public sealed class PriceHistoryTests
{
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);

    private static FakeBitvavoHandler Market() => new FakeBitvavoHandler()
        .On("ticker/24h", """[{"market":"BTC-EUR","open":"40000","last":"42000"}]""")
        .On("BTC-EUR/candles", FakeBitvavo.Candles(
            (FakeBitvavo.Now - 1 * Hour, 42000m),
            (FakeBitvavo.Now - 2 * Hour, 0m),       // no trades: skipped
            (FakeBitvavo.Now - 3 * Hour, 41000m),
            (FakeBitvavo.Now - 30 * Hour, 39000m))); // older than a day

    [Theory]
    [InlineData(HistoryRange.Day, "15m")]
    [InlineData(HistoryRange.Week, "1h")]
    [InlineData(HistoryRange.Month, "4h")]
    [InlineData(HistoryRange.Year, "1d")]
    public async Task Each_range_asks_for_its_own_candles(HistoryRange range, string interval)
    {
        var handler = Market();
        await using var sp = FakeBitvavo.Services(handler);

        await sp.GetRequiredService<IPriceHistory>().GetHistoryAsync("btc", range, CancellationToken.None);

        var candles = Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath == "/v2/BTC-EUR/candles");
        Assert.Contains($"interval={interval}&", candles.RequestUri!.Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_day_is_oldest_first_within_the_range_without_empty_candles()
    {
        await using var sp = FakeBitvavo.Services(Market());

        var points = await sp.GetRequiredService<IPriceHistory>().GetHistoryAsync("BTC", HistoryRange.Day, CancellationToken.None);

        Assert.Equal([41000m, 42000m], points.Select(p => p.PriceEur));
        Assert.Equal(FakeBitvavo.Now - 3 * Hour, points[0].Time);
    }

    [Fact]
    public async Task A_coin_without_a_euro_market_has_no_chart_and_no_candle_call()
    {
        var handler = Market();
        await using var sp = FakeBitvavo.Services(handler);

        var points = await sp.GetRequiredService<IPriceHistory>().GetHistoryAsync("NOPE", HistoryRange.Week, CancellationToken.None);

        Assert.Empty(points);
        Assert.DoesNotContain(handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("/candles", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_year_chart_reuses_the_daily_candles_behind_the_portfolio()
    {
        var handler = Market().On("balance", """[{"symbol":"BTC","available":"0.01","inOrder":"0"}]""").On("stakingBalance", "[]");
        await using var sp = FakeBitvavo.Services(handler);

        await sp.GetRequiredService<IPortfolioService>().GetPortfolioAsync(CancellationToken.None);
        await sp.GetRequiredService<IPriceHistory>().GetHistoryAsync("BTC", HistoryRange.Year, CancellationToken.None);
        await sp.GetRequiredService<IPriceHistory>().GetHistoryAsync("BTC", HistoryRange.Year, CancellationToken.None);

        Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath == "/v2/BTC-EUR/candles");
    }

    [Theory]
    [InlineData("1d", true, HistoryRange.Day)]
    [InlineData("1M", true, HistoryRange.Month)]
    [InlineData("5Y", false, default(HistoryRange))]
    [InlineData(null, false, default(HistoryRange))]
    public void Ranges_parse_from_their_labels(string? label, bool ok, HistoryRange expected)
    {
        Assert.Equal(ok, HistoryRanges.TryParse(label, out var range));
        Assert.Equal(expected, range);
    }
}
