using System.Text;
using CrippledToe.Portfolio.Exchanges;
using CrippledToe.Portfolio.Kraken;
using CrippledToe.Portfolio.Live;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace CrippledToe.Portfolio.Tests;

public sealed class KrakenTests
{
    private const string ReadOnlyKey = """{"permissions":["query-funds","query-ledger"]}""";
    private static readonly ExchangeCredentials Key = new("kraken-key", Convert.ToBase64String("private"u8));
    private static readonly DateTimeOffset Now = FakeBitvavo.Now;

    private static FakeBitvavoHandler BitvavoMarket() => new FakeBitvavoHandler()
        .On("ticker/24h", """[{"market":"BTC-EUR","open":"40000","last":"42000"},{"market":"XMR-EUR","open":null,"last":null}]""")
        .On("assets", """[{"symbol":"BTC","name":"Bitcoin"}]""")
        .On("BTC-EUR/candles", "[]");

    private static async Task<ServiceProvider> ConnectedAsync(FakeKrakenHandler kraken, FakeBitvavoHandler? bitvavo = null, bool withBitvavoKey = false)
    {
        var sp = FakeBitvavo.Services(bitvavo ?? BitvavoMarket(), withKey: withBitvavoKey, kraken: kraken.On("GetApiKeyInfo", ReadOnlyKey));
        await sp.GetRequiredService<IExchangeConnections>().ConnectAsync("kraken", Key, CancellationToken.None);
        return sp;
    }

    /// <summary>The worked example in Kraken's own documentation.</summary>
    [Fact]
    public void Signature_matches_krakens_example() => Assert.Equal(
        "4/dpxb3iT4tp/ZCVEwSnEsLxx0bqyhLpdfOpc6fn7OR8+UClSV5n9E6aSS8MPtnRfp32bAb0nmbRn6H8ndwLUQ==",
        KrakenSigner.Sign(
            "kQH5HW/8p1uGOVjbgWA7FunAmGO8lsSUXNsu3eow76sz84Q18fWxnyRzBHCd3pd5nE9qa99HAZtuZuj6F1huXg==",
            "/0/private/AddOrder",
            1616492376594,
            "nonce=1616492376594&ordertype=limit&pair=XBTUSD&price=37500&type=buy&volume=1.25"));

    [Theory]
    [InlineData("XXBT", "BTC", false)]
    [InlineData("XBT.M", "BTC", true)]
    [InlineData("XXDG", "DOGE", false)]
    [InlineData("ETH2.S", "ETH", true)]
    [InlineData("DOT28.S", "DOT", true)]
    [InlineData("SOL.F", "SOL", false)]
    [InlineData("ZEUR", "EUR", false)]
    [InlineData("EUR.HOLD", "EUR", false)]
    [InlineData("XCN", "XCN", false)]
    [InlineData("ZEREBRO", "ZEREBRO", false)]
    [InlineData("C98", "C98", false)]
    public void Asset_names_become_tickers(string krakenName, string ticker, bool isStaked) =>
        Assert.Equal((ticker, isStaked), KrakenAssets.Parse(krakenName));

    [Fact]
    public async Task Balances_merge_with_bitvavo_and_staked_kinds_add_up()
    {
        var kraken = new FakeKrakenHandler().On("BalanceEx", """
            {"ZEUR":{"balance":"25.50","hold_trade":"5.00"},
             "XXBT":{"balance":"0.0010","hold_trade":"0.0004"},
             "XBT.M":{"balance":"0.0020","hold_trade":"0"},
             "KFEE":{"balance":"120","hold_trade":"0"},
             "ADA":{"balance":"0.0000","hold_trade":"0"}}
            """);
        var bitvavo = BitvavoMarket().On("balance", """[{"symbol":"BTC","available":"0.001","inOrder":"0"}]""").On("stakingBalance", "[]");
        await using var sp = await ConnectedAsync(kraken, bitvavo, withBitvavoKey: true);

        var snapshot = await sp.GetRequiredService<IPortfolioService>().GetPortfolioAsync(CancellationToken.None);

        var btc = Assert.Single(snapshot.Holdings);
        Assert.Equal((0.004m, 0.0016m, 0.0004m, 0.002m), (btc.Amount, btc.Available, btc.InOrder, btc.Staked));
        Assert.Equal(["bitvavo", "kraken"], btc.Sources);
        Assert.Equal(25.5m, snapshot.CashEur);
        Assert.All(snapshot.Exchanges.Where(e => btc.Sources.Contains(e.Id)), e => Assert.Equal(ExchangeState.Connected, e.State));
    }

    [Fact]
    public async Task A_coin_bitvavo_does_not_sell_gets_its_price_and_chart_from_kraken()
    {
        var kraken = new FakeKrakenHandler()
            .On("BalanceEx", """{"XXMR":{"balance":"2","hold_trade":"0"}}""")
            .Candles("XMR/EUR", 15, (Now - TimeSpan.FromHours(25), "200"), (Now - TimeSpan.FromMinutes(20), "240"), (Now - TimeSpan.FromMinutes(5), "250"))
            .Candles("XMR/EUR", 1440, (Now - TimeSpan.FromDays(8), "125"), (Now - TimeSpan.FromHours(12), "250"));
        await using var sp = await ConnectedAsync(kraken);

        var snapshot = await sp.GetRequiredService<IPortfolioService>().GetPortfolioAsync(CancellationToken.None);
        var day = await sp.GetRequiredService<IPriceHistory>().GetHistoryAsync("XMR", HistoryRange.Day, CancellationToken.None);
        var quotes = await sp.GetRequiredService<IPriceSource>().GetQuotesAsync(["XMR", "BTC"], CancellationToken.None);

        var monero = Assert.Single(snapshot.Holdings);
        Assert.Equal((500m, 25m, 100m, (decimal?)null), (monero.ValueEur, monero.Change1DPercent, monero.Change1WPercent, monero.Change1YPercent));
        Assert.Equal([240m, 250m], day.Select(p => p.PriceEur));
        Assert.Equal((false, true), (quotes["XMR"].IsOnBitvavo, quotes["BTC"].IsOnBitvavo));
        Assert.Equal(2, kraken.Requests.Count(r => r.Path.EndsWith("/OHLC", StringComparison.Ordinal))); // cached
    }

    [Fact]
    public async Task Trades_and_instant_buys_count_with_their_euro_fees()
    {
        var kraken = new FakeKrakenHandler()
            .On("Ledgers", """
                {"ledger":{
                  "L1":{"refid":"T1","time":1765400000.12,"type":"trade","asset":"ZEUR","amount":"-20.0000","fee":"0.0800"},
                  "L2":{"refid":"T1","time":1765400000.12,"type":"trade","asset":"XXBT","amount":"0.00025","fee":"0"},
                  "L3":{"refid":"T2","time":1765400100,"type":"trade","asset":"ZEUR","amount":"50.0000","fee":"0.2000"},
                  "L4":{"refid":"T2","time":1765400100,"type":"trade","asset":"XETH","amount":"-0.02","fee":"0"}},
                 "cursor":{"next":"page two"}}
                """)
            .On("Ledgers", """
                {"ledger":{
                  "L5":{"refid":"T3","time":1765400200,"type":"spend","asset":"EUR.HOLD","amount":"-9.5","fee":"0.5"},
                  "L6":{"refid":"T3","time":1765400200,"type":"receive","asset":"KAS","amount":"400","fee":"0"}}}
                """);
        await using var sp = await ConnectedAsync(kraken);

        var history = await sp.GetRequiredService<IPortfolioService>().GetTradesAsync(DateTimeOffset.FromUnixTimeSeconds(1765400000), Now, CancellationToken.None);

        Assert.Empty(history.Warnings);
        Assert.Equal(
            [(TradeSide.Buy, "KAS", 400m, 10m), (TradeSide.Sell, "ETH", 0.02m, 49.8m), (TradeSide.Buy, "BTC", 0.00025m, 20.08m)],
            history.Trades.Select(t => (t.Side, t.Symbol, t.Amount, t.TotalEur)));
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1765400000), history.Trades[^1].At);
        var pages = kraken.Requests.Where(r => r.Path == "/0/private/Ledgers").Select(r => r.Body).ToList();
        Assert.Contains("type=trade%2Csale", pages[0], StringComparison.Ordinal);
        Assert.Contains("start=1765399999", pages[0], StringComparison.Ordinal);
        Assert.Contains($"end={Now.ToUnixTimeSeconds()}", pages[0], StringComparison.Ordinal);
        Assert.Contains("cursor=page%20two", pages[1], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""["query-funds","query-ledger","withdraw-funds"]""", "more than read")]
    [InlineData("""["query-funds","query-ledger","modify-trades"]""", "more than read")]
    [InlineData("""["query-funds","query-ledger","something-new"]""", "more than read")]
    [InlineData("""["query-funds"]""", "can't read enough")]
    public async Task A_key_with_the_wrong_permissions_is_not_stored(string permissions, string reason)
    {
        var kraken = new FakeKrakenHandler().On("GetApiKeyInfo", $$"""{"permissions":{{permissions}}}""");
        await using var sp = FakeBitvavo.Services(BitvavoMarket(), withKey: false, kraken: kraken);

        var ex = await Assert.ThrowsAsync<ExchangeException>(() =>
            sp.GetRequiredService<IExchangeConnections>().ConnectAsync("kraken", Key, CancellationToken.None));

        Assert.Equal(ExchangeErrorKind.Unauthorized, ex.Kind);
        Assert.Contains(reason, ex.Message, StringComparison.Ordinal);
        Assert.Null(sp.GetRequiredService<IExchangeCredentialStore>().Find("kraken"));
    }

    [Theory]
    [InlineData("EAPI:Invalid key", ExchangeErrorKind.Unauthorized)]
    [InlineData("EGeneral:Permission denied", ExchangeErrorKind.Unauthorized)]
    [InlineData("EAPI:Rate limit exceeded", ExchangeErrorKind.RateLimited)]
    [InlineData("EService:Unavailable", ExchangeErrorKind.Unavailable)]
    public async Task Errors_in_a_successful_answer_are_recognised(string error, ExchangeErrorKind kind)
    {
        await using var sp = FakeBitvavo.Services(BitvavoMarket(), withKey: false, kraken: new FakeKrakenHandler().Fail("GetApiKeyInfo", error));

        var ex = await Assert.ThrowsAsync<ExchangeException>(() =>
            sp.GetRequiredService<IExchangeConnections>().ConnectAsync("kraken", Key, CancellationToken.None));

        Assert.Equal(kind, ex.Kind);
        Assert.Contains(error, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_cut_off_private_key_is_explained_without_calling_kraken()
    {
        var kraken = new FakeKrakenHandler();
        await using var sp = FakeBitvavo.Services(BitvavoMarket(), withKey: false, kraken: kraken);

        var ex = await Assert.ThrowsAsync<ExchangeException>(() => sp.GetRequiredService<IExchangeConnections>()
            .ConnectAsync("kraken", new ExchangeCredentials("key", "abc"), CancellationToken.None));

        Assert.Contains("private key", ex.Message, StringComparison.Ordinal);
        Assert.Empty(kraken.Requests);
    }

    [Fact]
    public async Task Nonces_always_go_up_even_when_the_clock_stands_still()
    {
        var kraken = new FakeKrakenHandler().On("BalanceEx", "{}");
        await using var sp = await ConnectedAsync(kraken);
        var client = sp.GetRequiredService<KrakenClient>();

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => client.GetBalancesAsync(Key, CancellationToken.None)));

        var nonces = kraken.Requests.Select(r => long.Parse(r.Body["nonce=".Length..], System.Globalization.CultureInfo.InvariantCulture)).ToList();
        Assert.Equal(6, nonces.Distinct().Count());
        Assert.Equal(nonces.Order(), nonces);
    }

    [Fact]
    public void Live_prices_are_read_from_ticker_messages_only()
    {
        var ticker = """{"channel":"ticker","type":"update","data":[{"symbol":"XMR/EUR","last":250.5,"change_pct":3.79,"timestamp":"2026-12-23T11:36:45.591600Z"},{"symbol":"XMR/USD","last":290}]}""";

        var tick = Assert.Single(KrakenTickerFeed.ParseTicks(Encoding.UTF8.GetBytes(ticker), Now));

        Assert.Equal(("XMR", 250.5m, 3.79m), (tick.Symbol, tick.PriceEur, tick.Change1DPercent));
        Assert.Equal(new DateTimeOffset(2026, 12, 23, 11, 36, 45, TimeSpan.Zero), tick.At, TimeSpan.FromSeconds(1));
        Assert.Empty(KrakenTickerFeed.ParseTicks("""{"channel":"heartbeat"}"""u8.ToArray(), Now));
        Assert.Empty(KrakenTickerFeed.ParseTicks("""{"error":"Currency pair not supported NOPE/EUR","method":"subscribe","success":false}"""u8.ToArray(), Now));
    }
}
