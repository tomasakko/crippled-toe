using CrippledToe.Portfolio.Exchanges;

namespace CrippledToe.Portfolio.Demo;

/// <summary>
/// A made-up wallet with a few coins and some cash, valued at real Bitvavo prices. For trying the
/// portfolio and live prices before the real account holds anything. Turn on with <c>Exchanges:Demo:Enabled</c>.
/// </summary>
internal sealed class DemoWalletConnector : IExchangeConnector
{
    public const string ExchangeId = "demo";

    /// <summary>Config switch that adds this wallet.</summary>
    public const string EnabledSetting = "Exchanges:Demo:Enabled";

    private static readonly IReadOnlyList<ExchangeBalance> Balances =
    [
        new("BTC", 0.0221m),
        new("ETH", 0.21m, Staked: 0.1m),
        new("SOL", 3.4m),
        new("KAS", 2400m),
        new("XRP", 64m),
        new("EUR", 42.5m),
    ];

    public string Id => ExchangeId;

    public string DisplayName => "Demo wallet";

    public bool IsConfigured => true;

    public Task<IReadOnlyList<ExchangeBalance>> GetBalancesAsync(CancellationToken ct) => Task.FromResult(Balances);

    public Task VerifyCredentialsAsync(ExchangeCredentials credentials, CancellationToken ct) =>
        throw new ExchangeException(ExchangeErrorKind.Unauthorized, "The demo wallet needs no key.");
}

