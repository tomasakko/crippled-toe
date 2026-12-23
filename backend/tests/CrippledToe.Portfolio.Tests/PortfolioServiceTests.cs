using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.DependencyInjection;

namespace CrippledToe.Portfolio.Tests;

public sealed class PortfolioServiceTests
{
    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    private static FakeBitvavoHandler Market() => new FakeBitvavoHandler()
        .On("ticker/24h", """
            [{"market":"BTC-EUR","open":"40000","last":"42000"},
             {"market":"ETH-EUR","open":"3000","last":"2850"},
             {"market":"NEW-EUR","open":null,"last":"2"}]
            """)
        .On("assets", """[{"symbol":"BTC","name":"Bitcoin"},{"symbol":"ETH","name":"Ethereum"},{"symbol":"EUR","name":"Euro"}]""")
        .On("BTC-EUR/candles", FakeBitvavo.Candles(
            (FakeBitvavo.Now - 1 * Day, 41000m),
            (FakeBitvavo.Now - 8 * Day, 35000m),   // ended 7 days ago: the 1W reference
            (FakeBitvavo.Now - 366 * Day, 21000m))) // ended 365 days ago: the 1Y reference
        .On("ETH-EUR/candles", FakeBitvavo.Candles((FakeBitvavo.Now - 1 * Day, 2900m)));

    [Fact]
    public async Task Without_a_key_bitvavo_is_not_configured_and_nothing_is_called()
    {
        var handler = Market();
        await using var sp = FakeBitvavo.Services(handler, withKey: false);

        var snapshot = await sp.GetRequiredService<IPortfolioService>().GetPortfolioAsync(CancellationToken.None);

        var bitvavo = Assert.Single(snapshot.Exchanges, e => e.Id == "bitvavo");
        Assert.Equal(("bitvavo", ExchangeState.NotConfigured), (bitvavo.Id, bitvavo.State));
        Assert.Empty(snapshot.Holdings);
        Assert.Equal(0m, snapshot.TotalEur);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Empty_account_is_connected_with_no_holdings_and_no_price_calls()
    {
        var handler = Market().On("balance", "[]").On("stakingBalance", "[]");
        await using var sp = FakeBitvavo.Services(handler);

        var snapshot = await sp.GetRequiredService<IPortfolioService>().GetPortfolioAsync(CancellationToken.None);

        var bitvavo = Assert.Single(snapshot.Exchanges, e => e.Id == "bitvavo");
        Assert.Equal(ExchangeState.Connected, bitvavo.State);
        Assert.Equal(FakeBitvavo.Now, bitvavo.SyncedAt);
        Assert.Empty(snapshot.Holdings);
        Assert.Equal((0m, 0m), (snapshot.TotalEur, snapshot.CashEur));
        Assert.Empty(snapshot.Warnings);
        Assert.Equal(["balance", "stakingBalance"], handler.Requests.Select(r => r.RequestUri!.AbsolutePath["/v2/".Length..]).Order());
    }

    [Fact]
    public async Task Cash_only_account_counts_euros_in_the_total()
    {
        var handler = Market().On("balance", """[{"symbol":"EUR","available":"150.00","inOrder":"0"}]""").On("stakingBalance", "[]");
        await using var sp = FakeBitvavo.Services(handler);

        var snapshot = await sp.GetRequiredService<IPortfolioService>().GetPortfolioAsync(CancellationToken.None);

        Assert.Empty(snapshot.Holdings);
        Assert.Equal((150m, 150m), (snapshot.TotalEur, snapshot.CashEur));
    }

    [Fact]
    public async Task Holdings_merge_balance_and_staking_and_get_prices_and_changes()
    {
        var handler = Market()
            .On("balance", """
                [{"symbol":"EUR","available":"25.50","inOrder":"0"},
                 {"symbol":"BTC","available":"0.001","inOrder":"0.0005"},
                 {"symbol":"ETH","available":"0.1","inOrder":"0"},
                 {"symbol":"NOPE","available":"5","inOrder":"0"}]
                """)
            .On("stakingBalance", """[{"symbol":"ETH","amount":"0.1"}]""");
        await using var sp = FakeBitvavo.Services(handler);

        var snapshot = await sp.GetRequiredService<IPortfolioService>().GetPortfolioAsync(CancellationToken.None);

        Assert.Equal(["ETH", "BTC", "NOPE"], snapshot.Holdings.Select(h => h.Symbol)); // biggest value first

        var btc = snapshot.Holdings[1];
        Assert.Equal("Bitcoin", btc.Name);
        Assert.Equal((0.0015m, 0.001m, 0.0005m), (btc.Amount, btc.Available, btc.InOrder));
        Assert.Equal(42000m, btc.PriceEur);
        Assert.Equal(63m, btc.ValueEur);
        Assert.Equal(5m, btc.Change1DPercent);    // 40000 -> 42000
        Assert.Equal(20m, btc.Change1WPercent);   // 35000 -> 42000
        Assert.Equal(100m, btc.Change1YPercent);  // 21000 -> 42000
        Assert.Equal(["bitvavo"], btc.Sources);

        var eth = snapshot.Holdings[0];
        Assert.Equal((0.2m, 0.1m), (eth.Amount, eth.Staked));
        Assert.Equal(570m, eth.ValueEur);
        Assert.Equal(-5m, eth.Change1DPercent);
        Assert.Null(eth.Change1WPercent); // candles don't reach a week back
        Assert.Null(eth.Change1YPercent);

        var nope = snapshot.Holdings[2]; // no EUR market: listed, but not valued
        Assert.Equal(("NOPE", null, null), (nope.Name, nope.PriceEur, nope.ValueEur));

        Assert.Equal(25.5m, snapshot.CashEur);
        Assert.Equal(63m + 570m + 25.5m, snapshot.TotalEur);
        Assert.Contains(snapshot.Warnings, w => w.Contains("no euro price", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rejected_key_shows_as_an_error_on_the_exchange()
    {
        var handler = Market()
            .On("balance", """{"errorCode":305,"error":"No active API key found."}""", System.Net.HttpStatusCode.Forbidden)
            .On("stakingBalance", "[]");
        await using var sp = FakeBitvavo.Services(handler);

        var snapshot = await sp.GetRequiredService<IPortfolioService>().GetPortfolioAsync(CancellationToken.None);

        var bitvavo = Assert.Single(snapshot.Exchanges, e => e.Id == "bitvavo");
        Assert.Equal(ExchangeState.Error, bitvavo.State);
        Assert.Contains("refused the API key", bitvavo.Message, StringComparison.Ordinal);
        Assert.Contains("No active API key found.", bitvavo.Message, StringComparison.Ordinal);
        Assert.Empty(snapshot.Holdings);
    }

    [Fact]
    public async Task Failing_prices_keep_the_holdings_with_a_warning()
    {
        var handler = new FakeBitvavoHandler()
            .On("balance", """[{"symbol":"BTC","available":"0.01","inOrder":"0"}]""")
            .On("stakingBalance", "[]")
            .On("ticker/24h", "oops", System.Net.HttpStatusCode.ServiceUnavailable);
        await using var sp = FakeBitvavo.Services(handler);

        var snapshot = await sp.GetRequiredService<IPortfolioService>().GetPortfolioAsync(CancellationToken.None);

        var btc = Assert.Single(snapshot.Holdings);
        Assert.Null(btc.ValueEur);
        Assert.Equal(ExchangeState.Connected, snapshot.Exchanges[0].State);
        Assert.Contains(snapshot.Warnings, w => w.StartsWith("Prices are unavailable", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Market_data_is_cached_between_refreshes()
    {
        var handler = Market().On("balance", """[{"symbol":"BTC","available":"0.01","inOrder":"0"}]""").On("stakingBalance", "[]");
        await using var sp = FakeBitvavo.Services(handler);
        var service = sp.GetRequiredService<IPortfolioService>();

        await service.GetPortfolioAsync(CancellationToken.None);
        await service.GetPortfolioAsync(CancellationToken.None);

        var paths = handler.Requests.Select(r => r.RequestUri!.AbsolutePath).ToList();
        Assert.Equal(2, paths.Count(p => p == "/v2/balance"));
        Assert.Equal(1, paths.Count(p => p == "/v2/ticker/24h"));
        Assert.Equal(1, paths.Count(p => p == "/v2/BTC-EUR/candles"));
    }

    [Fact]
    public async Task Trades_count_euros_with_their_fees_and_skip_the_rest()
    {
        var handler = Market().On("account/history", """
            {"items":[
              {"transactionId":"1","executedAt":"2026-12-10T09:00:00.000Z","type":"buy","priceCurrency":"EUR","priceAmount":"80000",
               "sentCurrency":"EUR","sentAmount":"19.85","receivedCurrency":"BTC","receivedAmount":"0.00024812","feesCurrency":"EUR","feesAmount":"0.15","address":null},
              {"transactionId":"2","executedAt":1765400000000,"type":"buy","sentCurrency":"EUR","sentAmount":20,"receivedCurrency":"eth",
               "receivedAmount":"0.007","feesCurrency":"ETH","feesAmount":"0.00001"},
              {"transactionId":"3","executedAt":"2026-12-11T09:00:00.000Z","type":"buy","sentCurrency":"USDC","sentAmount":"5",
               "receivedCurrency":"KAS","receivedAmount":"50"},
              {"transactionId":"4","executedAt":"2026-12-09T09:00:00.000Z","type":"sell","sentCurrency":"SOL","sentAmount":"0.5",
               "receivedCurrency":"EUR","receivedAmount":"60","feesCurrency":"EUR","feesAmount":"0.15"}
            ],"currentPage":1,"totalPages":1,"maxItems":100}
            """);
        await using var sp = FakeBitvavo.Services(handler);

        var (from, until) = (new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var history = await sp.GetRequiredService<IPortfolioService>().GetTradesAsync(from, until, CancellationToken.None);

        Assert.Empty(history.Warnings);
        Assert.Equal(
            [
                (TradeSide.Buy, "BTC", 0.00024812m, 20m, 0.15m, "Bitvavo"),
                (TradeSide.Sell, "SOL", 0.5m, 59.85m, 0.15m, "Bitvavo"),
                (TradeSide.Buy, "ETH", 0.007m, 20m, 0m, "Bitvavo"),
            ],
            history.Trades.Select(t => (t.Side, t.Symbol, t.Amount, t.TotalEur, t.FeeEur, t.Exchange)));
        var queries = handler.Requests.Select(r => r.RequestUri!.Query).ToList();
        Assert.Contains(queries, q => q.Contains("type=buy", StringComparison.Ordinal));
        Assert.Contains(queries, q => q.Contains("type=sell", StringComparison.Ordinal));
        Assert.All(queries, q => Assert.Contains($"fromDate={from.ToUnixTimeMilliseconds()}", q, StringComparison.Ordinal));
        Assert.All(queries, q => Assert.Contains($"toDate={until.ToUnixTimeMilliseconds()}", q, StringComparison.Ordinal));
        Assert.All(handler.Requests, r => Assert.True(r.Headers.Contains("Bitvavo-Access-Signature")));
    }

    [Fact]
    public async Task More_trades_than_one_read_takes_give_a_warning()
    {
        var handler = Market().On("account/history", """{"items":[],"currentPage":1,"totalPages":99,"maxItems":100}""");
        await using var sp = FakeBitvavo.Services(handler);

        var history = await sp.GetRequiredService<IPortfolioService>().GetTradesAsync(FakeBitvavo.Now, null, CancellationToken.None);

        Assert.Contains("the oldest are missing", Assert.Single(history.Warnings), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unreadable_trades_give_a_warning_not_an_error()
    {
        var handler = Market().On("account/history", """{"errorCode":305,"error":"No active API key found."}""", System.Net.HttpStatusCode.Forbidden);
        await using var sp = FakeBitvavo.Services(handler);

        var history = await sp.GetRequiredService<IPortfolioService>().GetTradesAsync(FakeBitvavo.Now, null, CancellationToken.None);

        Assert.Empty(history.Trades);
        Assert.Contains("could not be read", Assert.Single(history.Warnings), StringComparison.Ordinal);
    }
}
