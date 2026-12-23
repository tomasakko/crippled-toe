using CrippledToe.Portfolio.Exchanges;

namespace CrippledToe.Portfolio.Wallets;

/// <summary>The user's addresses on one network as a portfolio source, so a network that is down doesn't hide the others.</summary>
internal sealed class WalletConnector(WalletNetwork network, WalletAddresses addresses) : IExchangeConnector
{
    public string Id { get; } = $"wallet-{network.Symbol.ToLowerInvariant()}";

    public string DisplayName => $"{network.Name} wallet";

    public bool IsConfigured => addresses.On(network).Count > 0;

    public async Task<IReadOnlyList<ExchangeBalance>> GetBalancesAsync(CancellationToken ct)
    {
        var amounts = await Task.WhenAll(addresses.On(network).Select(a => addresses.GetBalanceAsync(network, a.Address, ct))).ConfigureAwait(false);
        var total = amounts.Sum();
        return total > 0 ? [new ExchangeBalance(network.Symbol, total)] : [];
    }
}
