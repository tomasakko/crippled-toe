using CrippledToe.Core.Storage;
using CrippledToe.Portfolio.Exchanges;

namespace CrippledToe.Portfolio.Wallets;

/// <summary>A public address the user added. It can only be looked at: nothing here can move coins.</summary>
/// <param name="Symbol">The network's coin, e.g. <c>BTC</c>.</param>
/// <param name="Name">The user's own name for it, e.g. "Ledger"; empty when not given.</param>
public sealed record WalletAddress(Guid Id, string Symbol, string Address, string Name);

/// <param name="Amount">Coins on the address, or null when it couldn't be read just now.</param>
public sealed record WalletAddressBalance(Guid Id, string Symbol, string Address, string Name, decimal? Amount);

/// <summary>The public addresses that count towards the portfolio.</summary>
public interface IWalletAddresses
{
    Task<IReadOnlyList<WalletAddressBalance>> ListAsync(CancellationToken ct);

    /// <summary>
    /// Reads the address once and keeps it when that works. Throws <see cref="ExchangeException"/> with a message
    /// for the user when it isn't an address, is there already, or can't be read.
    /// </summary>
    Task<WalletAddressBalance> AddAsync(string? address, string? name, CancellationToken ct);

    bool Remove(Guid id);
}

internal sealed class WalletAddresses(IValueStore store, IEnumerable<WalletNetwork> networks, TimeProvider clock) : IWalletAddresses
{
    public const string StoreName = "wallet-addresses";
    public const int MaxAddresses = 20;
    public const int MaxNameLength = 40;

    // The free services ask for restraint, and a block takes longer than this on Bitcoin anyway.
    private static readonly TimeSpan BalanceLifetime = TimeSpan.FromMinutes(2);

    private readonly IStoredValue<List<WalletAddress>> _addresses = store.Open<List<WalletAddress>>(StoreName, () => []);
    private readonly TimedCache _balances = new(clock);

    public IReadOnlyList<WalletAddress> On(WalletNetwork network) => [.. _addresses.Read().Where(a => a.Symbol == network.Symbol)];

    public Task<decimal> GetBalanceAsync(WalletNetwork network, string address, CancellationToken ct) =>
        _balances.GetOrAddAsync(address, BalanceLifetime, () => network.GetBalanceAsync(address, ct));

    public async Task<IReadOnlyList<WalletAddressBalance>> ListAsync(CancellationToken ct) =>
        await Task.WhenAll(_addresses.Read().Select(async saved =>
        {
            try
            {
                var network = networks.First(n => n.Symbol == saved.Symbol);
                return WithAmount(saved, await GetBalanceAsync(network, saved.Address, ct).ConfigureAwait(false));
            }
            catch (ExchangeException)
            {
                return WithAmount(saved, null);
            }
        })).ConfigureAwait(false);

    public async Task<WalletAddressBalance> AddAsync(string? address, string? name, CancellationToken ct)
    {
        var typed = address?.Trim() ?? "";
        var label = name?.Trim() ?? "";
        var network = networks.FirstOrDefault(n => n.Matches(typed))
            ?? throw Refused("This is not a Bitcoin, Ethereum or Kaspa address. Copy it from your wallet's Receive screen.");
        if (label.Length > MaxNameLength) throw Refused($"Keep the name under {MaxNameLength} characters.");
        RefuseWhenFullOrKnown(_addresses.Read(), typed);

        var amount = await GetBalanceAsync(network, typed, ct).ConfigureAwait(false);
        var added = new WalletAddress(Guid.NewGuid(), network.Symbol, typed, label);
        _addresses.Update(all =>
        {
            // Again, now under the lock: a double tap must not count the same coins twice.
            RefuseWhenFullOrKnown(all, typed);
            return [.. all, added];
        });
        return WithAmount(added, amount);
    }

    public bool Remove(Guid id) => _addresses.Update(all =>
    {
        List<WalletAddress> rest = [.. all.Where(a => a.Id != id)];
        return (rest, rest.Count < all.Count);
    });

    private static void RefuseWhenFullOrKnown(List<WalletAddress> all, string address)
    {
        // Bitcoin's bc1 and Ethereum's 0x addresses mean the same in upper and lower case.
        if (all.Exists(a => string.Equals(a.Address, address, StringComparison.OrdinalIgnoreCase))) throw Refused("You already added this address.");
        if (all.Count >= MaxAddresses) throw Refused($"You can follow up to {MaxAddresses} addresses. Remove one first.");
    }

    private static WalletAddressBalance WithAmount(WalletAddress a, decimal? amount) => new(a.Id, a.Symbol, a.Address, a.Name, amount);

    private static ExchangeException Refused(string reason) => new(ExchangeErrorKind.InvalidAddress, reason);
}
