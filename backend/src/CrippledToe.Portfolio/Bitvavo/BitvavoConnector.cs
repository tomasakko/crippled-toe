using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Options;

namespace CrippledToe.Portfolio.Bitvavo;

/// <summary>Bitvavo account through a View-only API key: <c>/balance</c> plus <c>/stakingBalance</c>.</summary>
internal sealed class BitvavoConnector(BitvavoClient client, IOptions<BitvavoOptions> options) : IExchangeConnector
{
    public string Id => "bitvavo";

    public string DisplayName => "Bitvavo";

    public bool IsConfigured => options.Value.IsConfigured;

    public async Task<IReadOnlyList<ExchangeBalance>> GetBalancesAsync(CancellationToken ct)
    {
        if (!IsConfigured)
        {
            throw new ExchangeException(ExchangeErrorKind.Unauthorized, "Bitvavo is not connected: no API key is set.");
        }

        var balanceTask = client.GetBalanceAsync(ct);
        var stakingTask = client.GetStakingBalanceAsync(ct);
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
}
