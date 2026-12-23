using System.Net;
using System.Text;
using CrippledToe.Core.Storage;
using CrippledToe.Portfolio.Exchanges;
using CrippledToe.Portfolio.Wallets;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace CrippledToe.Portfolio.Tests;

public sealed class WalletAddressesTests : IDisposable
{
    // Well-known public addresses: Bitcoin's first block, Ethereum's deposit contract and Kaspa's biggest wallet.
    private const string Bitcoin = "1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa";
    private const string Ethereum = "0x00000000219ab540356cBB839Cbe05303d7705Fa";
    private const string Kaspa = "kaspa:qr760ctc2ygmpart0lae90v9hwhzu0klf7dp9x4tgp78mvd89k4c2gsxlf5fj";

    private readonly string _dir = FakeBitvavo.TempDirectory();
    private readonly FakeTimeProvider _clock = new(FakeBitvavo.Now);
    private readonly FakeServices _web = new()
    {
        ["mempool.space"] = """{"chain_stats":{"funded_txo_sum":250000000,"spent_txo_sum":100000000},"mempool_stats":{"funded_txo_sum":0,"spent_txo_sum":50000000}}""",
        ["ethereum-rpc.publicnode.com"] = """{"jsonrpc":"2.0","id":1,"result":"0xde0b6b3a7640000"}""",
        ["api.kaspa.org"] = """{"address":"kaspa:q","balance":250000000000}""",
    };
    private readonly LogLines _log = new();
    private readonly ServiceProvider _services;

    public WalletAddressesTests()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Exchanges:DataDirectory"] = _dir,
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging(b => b.SetMinimumLevel(LogLevel.Trace).AddProvider(_log));
        services.AddSingleton<TimeProvider>(_clock);
        services.AddSingleton<IPriceSource, NoPrices>();
        services.AddPortfolio(configuration).AddWalletAddresses(configuration);
        services.AddSingleton<IValueStore>(new FileValueStore(new StorageOptions { DataDirectory = _dir }));
        services.AddHttpClient(WalletNetwork.ClientName).ConfigurePrimaryHttpMessageHandler(() => _web);
        _services = services.BuildServiceProvider();
    }

    private IWalletAddresses Addresses => _services.GetRequiredService<IWalletAddresses>();

    public void Dispose()
    {
        _services.Dispose();
        _web.Dispose();
        _log.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    private Task<WalletAddressBalance> AddAsync(string address, string? name = null) => Addresses.AddAsync(address, name, CancellationToken.None);

    private Task<PortfolioSnapshot> ReadPortfolioAsync() =>
        _services.GetRequiredService<IPortfolioService>().GetPortfolioAsync(CancellationToken.None);

    [Theory]
    [InlineData(Bitcoin, "BTC", 1)] // 1.5 confirmed, 0.5 on its way out
    [InlineData(Ethereum, "ETH", 1)]
    [InlineData(Kaspa, "KAS", 2500)]
    public async Task The_network_and_its_coins_follow_from_the_address(string address, string symbol, int amount)
    {
        var added = await AddAsync($" {address} ", " Ledger ");

        Assert.Equal((symbol, address, "Ledger", (decimal?)amount), (added.Symbol, added.Address, added.Name, added.Amount));
        var holding = Assert.Single((await ReadPortfolioAsync()).Holdings);
        Assert.Equal((symbol, (decimal)amount), (holding.Symbol, holding.Amount));
        Assert.Equal($"wallet-{symbol.ToLowerInvariant()}", Assert.Single(holding.Sources));
    }

    [Theory]
    [InlineData("")]
    [InlineData("0x1234")]
    [InlineData("bitcoin")]
    [InlineData(Bitcoin + "/../../blocks")]
    [InlineData(Kaspa + "?x=1")]
    [InlineData(Ethereum + "\n0")]
    public async Task Anything_else_is_refused_without_asking_a_service(string text)
    {
        var refusal = await Assert.ThrowsAsync<ExchangeException>(() => AddAsync(text));

        Assert.Equal(ExchangeErrorKind.InvalidAddress, refusal.Kind);
        Assert.Empty(_web.AskedHosts);
    }

    [Fact]
    public async Task A_typing_mistake_the_network_notices_is_not_kept_or_asked_twice()
    {
        _web.Fail("mempool.space", HttpStatusCode.BadRequest);

        var refusal = await Assert.ThrowsAsync<ExchangeException>(() => AddAsync(Bitcoin));

        Assert.Equal(ExchangeErrorKind.InvalidAddress, refusal.Kind);
        Assert.Equal(["mempool.space"], _web.AskedHosts);
        Assert.Empty(await Addresses.ListAsync(CancellationToken.None));
    }

    [Fact]
    public async Task The_second_service_answers_when_the_first_is_down()
    {
        _web["blockstream.info"] = _web["mempool.space"];
        _web.Fail("mempool.space", HttpStatusCode.ServiceUnavailable);

        Assert.Equal(1m, (await AddAsync(Bitcoin)).Amount);
    }

    [Fact]
    public async Task An_ethereum_error_answer_is_not_a_balance_of_zero()
    {
        _web["ethereum-rpc.publicnode.com"] = """{"jsonrpc":"2.0","id":1,"error":{"code":-32000,"message":"busy"}}""";
        _web.Fail("eth.drpc.org", HttpStatusCode.TooManyRequests);

        var failure = await Assert.ThrowsAsync<ExchangeException>(() => AddAsync(Ethereum));

        Assert.Equal(ExchangeErrorKind.RateLimited, failure.Kind);
    }

    [Fact]
    public async Task The_same_address_counts_once()
    {
        await AddAsync(Ethereum);

        await Assert.ThrowsAsync<ExchangeException>(() => AddAsync(Ethereum.ToLowerInvariant()));

        Assert.Equal(1m, Assert.Single((await ReadPortfolioAsync()).Holdings).Amount);
    }

    [Fact]
    public async Task A_network_that_is_down_doesnt_hide_the_others()
    {
        await AddAsync(Bitcoin);
        await AddAsync(Kaspa);
        _web.Fail("api.kaspa.org", HttpStatusCode.BadGateway);
        _clock.Advance(TimeSpan.FromMinutes(3));

        var snapshot = await ReadPortfolioAsync();

        Assert.Equal("BTC", Assert.Single(snapshot.Holdings).Symbol);
        Assert.Equal(ExchangeState.Error, snapshot.Exchanges.Single(e => e.Id == "wallet-kas").State);
        var listed = await Addresses.ListAsync(CancellationToken.None);
        Assert.Equal([1m, null], listed.Select(a => a.Amount));
    }

    [Fact]
    public async Task Networks_without_addresses_are_left_out_and_removing_the_last_one_does_that_too()
    {
        var added = await AddAsync(Bitcoin);
        Assert.Contains((await ReadPortfolioAsync()).Exchanges, e => e.Id == "wallet-btc");

        Assert.True(Addresses.Remove(added.Id));
        Assert.False(Addresses.Remove(added.Id));

        Assert.Equal(["bitvavo", "kraken", "coinbase"], (await ReadPortfolioAsync()).Exchanges.Select(e => e.Id));
    }

    [Fact]
    public async Task Addresses_never_reach_the_log()
    {
        await AddAsync(Bitcoin);
        _web.Fail("mempool.space", HttpStatusCode.BadGateway);
        _web.Fail("blockstream.info", HttpStatusCode.BadGateway);
        _clock.Advance(TimeSpan.FromMinutes(3));
        await ReadPortfolioAsync();

        Assert.NotEmpty(_log.Lines);
        Assert.DoesNotContain(_log.Lines, line => line.Contains(Bitcoin, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>One canned answer per host. Hosts without one are down.</summary>
    private sealed class FakeServices : HttpMessageHandler
    {
        private readonly Dictionary<string, (HttpStatusCode Status, string Body)> _answers = new(StringComparer.Ordinal);

        public List<string> AskedHosts { get; } = [];

        public string this[string host]
        {
            get => _answers[host].Body;
            set => _answers[host] = (HttpStatusCode.OK, value);
        }

        public void Fail(string host, HttpStatusCode status) => _answers[host] = (status, "no");

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var host = request.RequestUri!.Host;
            lock (AskedHosts) AskedHosts.Add(host);
            var (status, body) = _answers.GetValueOrDefault(host, (HttpStatusCode.ServiceUnavailable, ""));
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    private sealed class NoPrices : IPriceSource
    {
        public Task<IReadOnlyDictionary<string, CoinQuote>> GetQuotesAsync(IReadOnlyCollection<string> symbols, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<string, CoinQuote>>(new Dictionary<string, CoinQuote>());
    }

    private sealed class LogLines : ILoggerProvider, ILogger
    {
        public List<string> Lines { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (Lines) Lines.Add(formatter(state, exception));
        }

        public void Dispose()
        {
        }
    }
}
