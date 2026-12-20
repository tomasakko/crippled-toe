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

    /// <summary>Enough pages for any month of personal buying; older pages are never needed for one period.</summary>
    public const int MaxHistoryPages = 5;

    public async Task<IReadOnlyList<ExchangeBalance>> GetBalancesAsync(CancellationToken ct)
    {
        var credentials = RequireCredentials();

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

    public async Task<IReadOnlyList<ExchangeBuy>> GetBuysAsync(DateTimeOffset since, CancellationToken ct)
    {
        var credentials = RequireCredentials();
        var buys = new List<ExchangeBuy>();
        for (var page = 1; page <= MaxHistoryPages; page++)
        {
            var history = await client.GetBuyHistoryAsync(credentials, since, page, ct).ConfigureAwait(false);
            buys.AddRange((history.Items ?? []).Select(ToBuy).OfType<ExchangeBuy>());
            if (page >= history.TotalPages) break;
        }
        return buys;
    }

    private static ExchangeBuy? ToBuy(TransactionDto t)
    {
        if (!string.Equals(t.Type, "buy", StringComparison.OrdinalIgnoreCase)
            || !IsEuro(t.SentCurrency)
            || t.ReceivedCurrency is not { Length: > 0 } coin
            || BitvavoClient.ReadTime(t.ExecutedAt) is not { } at)
        {
            return null;
        }
        var fees = IsEuro(t.FeesCurrency) ? BitvavoClient.ParseDecimal(BitvavoClient.ReadText(t.FeesAmount)) : 0;
        return new ExchangeBuy(coin.ToUpperInvariant(), BitvavoClient.ParseDecimal(BitvavoClient.ReadText(t.SentAmount)) + fees, at);
    }

    private static bool IsEuro(string? currency) => string.Equals(currency, "EUR", StringComparison.OrdinalIgnoreCase);

    private ExchangeCredentials RequireCredentials() => Credentials
        ?? throw new ExchangeException(ExchangeErrorKind.Unauthorized, "Bitvavo is not connected: no API key is set.");

    public Task VerifyCredentialsAsync(ExchangeCredentials credentials, CancellationToken ct) =>
        client.GetBalanceAsync(credentials, ct);
}
