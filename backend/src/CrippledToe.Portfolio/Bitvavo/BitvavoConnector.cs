using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Options;

namespace CrippledToe.Portfolio.Bitvavo;

/// <summary>
/// Bitvavo account through a View-only API key: <c>/balance</c> plus <c>/stakingBalance</c>.
/// The key entered in the app wins over one in configuration (user secrets, environment).
/// </summary>
internal sealed class BitvavoConnector(BitvavoClient client, IOptions<BitvavoOptions> options, IExchangeCredentialStore store)
    : IExchangeConnector
{
    public const string ExchangeId = "bitvavo";

    public string Id => ExchangeId;

    public string DisplayName => "Bitvavo";

    public bool IsConfigured => Credentials is not null;

    private ExchangeCredentials? Credentials =>
        store.Find(ExchangeId)
        ?? (options.Value.IsConfigured ? new ExchangeCredentials(options.Value.ApiKey, options.Value.ApiSecret) : null);

    public async Task<IReadOnlyList<ExchangeBalance>> GetBalancesAsync(CancellationToken ct)
    {
        var credentials = Credentials
            ?? throw new ExchangeException(ExchangeErrorKind.Unauthorized, "Bitvavo is not connected: no API key is set.");

        var balanceTask = client.GetBalanceAsync(credentials, ct);
        var stakingTask = client.GetStakingBalanceAsync(credentials, ct);
        var balances = await balanceTask.ConfigureAwait(false);
        var staking = await stakingTask.ConfigureAwait(false);

        var bySymbol = new Dictionary<string, ExchangeBalance>(StringComparer.OrdinalIgnoreCase);
        foreach (var b in balances)
        {
            var symbol = b.Symbol.ToUpperInvariant();
            var entry = bySymbol.GetValueOrDefault(symbol) ?? new ExchangeBalance(symbol, 0);
            bySymbol[symbol] = entry with
            {
                Available = entry.Available + BitvavoClient.ParseDecimal(b.Available),
                InOrder = entry.InOrder + BitvavoClient.ParseDecimal(b.InOrder),
            };
        }
        foreach (var s in staking)
        {
            var symbol = s.Symbol.ToUpperInvariant();
            var entry = bySymbol.GetValueOrDefault(symbol) ?? new ExchangeBalance(symbol, 0);
            bySymbol[symbol] = entry with { Staked = entry.Staked + BitvavoClient.ParseDecimal(s.Amount) };
        }

        return [.. bySymbol.Values.Where(b => b.Total > 0)];
    }

    public Task VerifyCredentialsAsync(ExchangeCredentials credentials, CancellationToken ct) =>
        client.GetBalanceAsync(credentials, ct);
}
