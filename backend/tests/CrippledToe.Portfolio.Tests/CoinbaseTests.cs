using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CrippledToe.Portfolio.Coinbase;
using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.DependencyInjection;

namespace CrippledToe.Portfolio.Tests;

public sealed class CoinbaseTests : IDisposable
{
    private const string KeyName = "organizations/11/apiKeys/22";
    private const string ViewOnly = """{"can_view":true,"can_trade":false,"can_transfer":false,"portfolio_uuid":"p-1","portfolio_type":"DEFAULT"}""";
    private const string Permissions = "/api/v3/brokerage/key_permissions";
    private const string Portfolio = "/api/v3/brokerage/portfolios/p-1";
    private const string Accounts = "/v2/accounts";

    private static readonly DateTimeOffset MonthStart = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly FakeCoinbase _coinbase = new()
    {
        [Permissions] = ViewOnly,
        [Portfolio] = """{"breakdown":{"spot_positions":[]}}""",
    };

    public void Dispose()
    {
        _key.Dispose();
        _coinbase.Dispose();
    }

    private ExchangeCredentials Credentials => new(KeyName, _key.ExportECPrivateKeyPem());

    private ServiceProvider Services()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.Configure<CredentialStoreOptions>(o => o.DataDirectory = FakeBitvavo.TempDirectory());
        services.AddPortfolio();
        services.AddHttpClient(CoinbaseClient.ClientName).ConfigurePrimaryHttpMessageHandler(() => _coinbase);
        return services.BuildServiceProvider();
    }

    private async Task<T> ConnectedAsync<T>(Func<IExchangeConnector, Task<T>> read)
    {
        await using var services = Services();
        await services.GetRequiredService<IExchangeConnections>().ConnectAsync("coinbase", Credentials, CancellationToken.None);
        return await read(services.GetServices<IExchangeConnector>().Single(c => c.Id == "coinbase"));
    }

    [Fact]
    public async Task Balances_add_up_per_coin_with_staked_coins_apart()
    {
        _coinbase[Portfolio] = """
            {"breakdown":{"spot_positions":[
              {"asset":"ETH","total_balance_crypto":0.5,"account_type":"ACCOUNT_TYPE_WALLET"},
              {"asset":"ETH","total_balance_crypto":1.25,"account_type":"ACCOUNT_TYPE_STAKED_FUNDS"},
              {"asset":"BTC","total_balance_crypto":0,"account_type":"ACCOUNT_TYPE_WALLET"},
              {"asset":"EUR","total_balance_crypto":42.5,"account_type":"ACCOUNT_TYPE_FIAT","is_cash":true}]}}
            """;

        var balances = await ConnectedAsync(c => c.GetBalancesAsync(CancellationToken.None));

        Assert.Equal([new ExchangeBalance("ETH", 0.5m, Staked: 1.25m), new ExchangeBalance("EUR", 42.5m)], balances);
    }

    [Theory]
    [InlineData("lines")]
    [InlineData("escaped")]
    [InlineData("one line")]
    [InlineData("bare")]
    [InlineData("pkcs8")]
    public async Task Every_call_carries_its_own_signed_token_however_the_key_was_pasted(string form)
    {
        var pem = _key.ExportECPrivateKeyPem();
        var secret = form switch
        {
            "escaped" => pem.ReplaceLineEndings("\\n") + "\\n",
            "one line" => pem.ReplaceLineEndings(""),
            "bare" => Convert.ToBase64String(_key.ExportECPrivateKey()),
            "pkcs8" => _key.ExportPkcs8PrivateKeyPem(),
            _ => pem,
        };
        Assert.Null(ExchangeCredentials.Problem(KeyName, secret));
        await using var services = Services();

        await services.GetRequiredService<IExchangeConnections>()
            .ConnectAsync("coinbase", new ExchangeCredentials(KeyName, secret), CancellationToken.None);

        Assert.Equal([Permissions, Portfolio], _coinbase.Requests.Select(r => r.Path));
        foreach (var (path, _, token) in _coinbase.Requests)
        {
            var parts = token.Split('.');
            Assert.True(_key.VerifyData(Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"), Base64Url.DecodeFromChars(parts[2]), HashAlgorithmName.SHA256));
            using var header = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[0]));
            using var claims = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[1]));
            Assert.Equal(("ES256", KeyName), (header.RootElement.GetProperty("alg").GetString(), header.RootElement.GetProperty("kid").GetString()));
            Assert.Equal($"GET api.coinbase.com{path}", claims.RootElement.GetProperty("uri").GetString());
            Assert.Equal(120, claims.RootElement.GetProperty("exp").GetInt64() - claims.RootElement.GetProperty("nbf").GetInt64());
        }
    }

    [Theory]
    [InlineData("""{"can_view":true,"can_trade":true,"can_transfer":false,"portfolio_uuid":"p-1"}""", "more than read")]
    [InlineData("""{"can_view":true,"can_trade":false,"can_transfer":true,"portfolio_uuid":"p-1"}""", "more than read")]
    [InlineData("""{"can_view":false,"can_trade":false,"can_transfer":false,"portfolio_uuid":"p-1"}""", "can't read")]
    public async Task Only_a_view_key_is_kept(string permissions, string reason)
    {
        _coinbase[Permissions] = permissions;
        await using var services = Services();

        var refusal = await Assert.ThrowsAsync<ExchangeException>(() =>
            services.GetRequiredService<IExchangeConnections>().ConnectAsync("coinbase", Credentials, CancellationToken.None));

        Assert.Equal(ExchangeErrorKind.Unauthorized, refusal.Kind);
        Assert.Contains(reason, refusal.Message, StringComparison.Ordinal);
        Assert.Null(services.GetRequiredService<IExchangeCredentialStore>().Find("coinbase"));
    }

    [Theory]
    [InlineData("not base64!")]
    [InlineData("q83vEjRWeJCrze8SNFZ4kKvN7xI0VniQq83vEjRWeJCrze8SNFZ4kKvN7xI0VniQq83vEjRWeJCrze8SNFZ4kA==")] // the shape of an Ed25519 secret
    public async Task Another_kind_of_key_is_explained_without_calling_coinbase(string secret)
    {
        await using var services = Services();

        var refusal = await Assert.ThrowsAsync<ExchangeException>(() => services.GetRequiredService<IExchangeConnections>()
            .ConnectAsync("coinbase", new ExchangeCredentials(KeyName, secret), CancellationToken.None));

        Assert.Contains("ECDSA", refusal.Message, StringComparison.Ordinal);
        Assert.Empty(_coinbase.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, ExchangeErrorKind.Unauthorized)]
    [InlineData(HttpStatusCode.TooManyRequests, ExchangeErrorKind.RateLimited)]
    [InlineData(HttpStatusCode.BadGateway, ExchangeErrorKind.Unavailable)]
    public async Task Refusals_become_readable_errors(HttpStatusCode status, ExchangeErrorKind kind)
    {
        _coinbase.Status = status;
        await using var services = Services();

        var error = await Assert.ThrowsAsync<ExchangeException>(() =>
            services.GetRequiredService<IExchangeConnections>().ConnectAsync("coinbase", Credentials, CancellationToken.None));

        Assert.Equal(kind, error.Kind);
    }

    [Fact]
    public async Task Trades_count_euros_from_simple_trades_and_orders_since_the_start()
    {
        _coinbase[Accounts] = """
            {"pagination":{"next_uri":null},"data":[
              {"id":"btc-1","balance":{"amount":"0.1","currency":"BTC"},"updated_at":"2026-12-20T10:00:00Z"},
              {"id":"SOL","balance":{"amount":"0","currency":"SOL"},"updated_at":"2024-01-01T00:00:00Z"},
              {"id":"eur-1","balance":{"amount":"5","currency":"EUR"},"updated_at":"2026-12-20T10:00:00Z"}]}
            """;
        _coinbase["/v2/accounts/btc-1/transactions"] = $$"""
            {"pagination":{"next_uri":"/v2/more"},"data":[
              {{Transaction("t1", "buy", "completed", "0.001", "50", "2026-12-20T10:00:00Z")}},
              {{Transaction("t2", "buy", "failed", "0.001", "50", "2026-12-19T10:00:00Z")}},
              {{Transaction("t3", "receive", "completed", "0.001", "50", "2026-12-18T10:00:00Z")}},
              {{Transaction("t4", "advanced_trade_fill", "completed", "0.002", "100", "2026-12-17T10:00:00Z", ("BTC-EUR", "BUY", "0.60"))}},
              {{Transaction("t5", "advanced_trade_fill", "completed", "-0.002", "-100", "2026-12-16T10:00:00Z", ("BTC-EUR", "SELL", "0.60"))}},
              {{Transaction("t6", "advanced_trade_fill", "completed", "0.002", "100", "2026-12-15T10:00:00Z", ("BTC-USDC", "BUY", "0.60"))}}]}
            """;
        _coinbase["/v2/accounts/btc-1/transactions?after=t6"] = $$"""
            {"pagination":{"next_uri":"/v2/more"},"data":[
              {{Transaction("t7", "buy", "completed", "0.001", "25", "2026-12-02T10:00:00Z")}},
              {{Transaction("t7b", "sell", "completed", "-0.001", "-30", "2026-12-01T10:00:00Z")}},
              {{Transaction("t8", "buy", "completed", "0.001", "99", "2026-11-30T10:00:00Z")}}]}
            """;

        var read = await ConnectedAsync(c => c.GetTradesAsync(MonthStart, null, CancellationToken.None));

        Assert.True(read.IsComplete);
        Assert.Equal<(TradeSide, decimal, decimal, decimal?)>(
            [
                (TradeSide.Buy, 0.001m, 50m, null), (TradeSide.Buy, 0.002m, 100.60m, 0.60m), (TradeSide.Sell, 0.002m, 99.40m, 0.60m),
                (TradeSide.Buy, 0.001m, 25m, null), (TradeSide.Sell, 0.001m, 30m, null),
            ],
            read.Trades.Select(t => (t.Side, t.Amount, t.TotalEur, t.FeeEur)));
        Assert.DoesNotContain(_coinbase.Requests, r => r.Path.Contains("SOL", StringComparison.Ordinal) || r.Path.Contains("eur-1", StringComparison.Ordinal));
        Assert.DoesNotContain(_coinbase.Requests, r => r.Query.Contains("t8", StringComparison.Ordinal));
    }

    private static string Transaction(
        string id, string type, string status, string amount, string euros, string at, (string Product, string Side, string Fee)? fill = null) => $$"""
        {"id":"{{id}}","type":"{{type}}","status":"{{status}}","amount":{"amount":"{{amount}}","currency":"BTC"},
         "native_amount":{"amount":"{{euros}}","currency":"EUR"},"created_at":"{{at}}"
         {{(fill is { } f ? $$""","advanced_trade_fill":{"product_id":"{{f.Product}}","order_side":"{{f.Side}}","commission":"{{f.Fee}}"}""" : "")}}}
        """;

    /// <summary>One canned answer per path (plus <c>?after=</c> the page's cursor); anything else is not found.</summary>
    private sealed class FakeCoinbase : HttpMessageHandler
    {
        private readonly Dictionary<string, string> _answers = new(StringComparer.Ordinal);

        public List<(string Path, string Query, string Token)> Requests { get; } = [];

        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        public string this[string path]
        {
            set => _answers[path] = value;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!;
            var after = System.Web.HttpUtility.ParseQueryString(uri.Query)["starting_after"];
            lock (Requests) Requests.Add((uri.AbsolutePath, uri.Query, request.Headers.Authorization!.Parameter!));
            var isKnown = _answers.TryGetValue(uri.AbsolutePath + (after is null ? "" : $"?after={after}"), out var body);
            return Task.FromResult(new HttpResponseMessage(isKnown ? Status : HttpStatusCode.NotFound)
            {
                Content = new StringContent(body ?? "", Encoding.UTF8, "application/json"),
            });
        }
    }
}
