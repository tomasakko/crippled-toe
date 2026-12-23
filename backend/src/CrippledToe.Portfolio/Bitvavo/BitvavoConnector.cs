using System.Text.Json;
using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Options;

namespace CrippledToe.Portfolio.Bitvavo;

/// <summary>
/// Bitvavo account through a View-only API key: <c>/balance</c> plus <c>/stakingBalance</c>.
/// The key entered in the app wins over one in configuration (user secrets, environment).
/// </summary>
internal sealed class BitvavoConnector(BitvavoClient client, IOptions<BitvavoOptions> options, IExchangeCredentialStore store)
    : IKeyedExchangeConnector
{
    public const string ExchangeId = "bitvavo";

    public string Id => ExchangeId;

    public string DisplayName => "Bitvavo";

    public bool IsConfigured => Credentials is not null;

    private ExchangeCredentials? Credentials =>
        store.Find(ExchangeId)
        ?? (options.Value.IsConfigured ? new ExchangeCredentials(options.Value.ApiKey, options.Value.ApiSecret) : null);

    /// <summary>2,000 buys and as many sales: far more than a year of personal trading.</summary>
    public const int MaxHistoryPages = 20;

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
                Available = entry.Available + JsonText.ParseDecimal(b.Available),
                InOrder = entry.InOrder + JsonText.ParseDecimal(b.InOrder),
            };
        }
        foreach (var s in staking)
        {
            var symbol = s.Symbol.ToUpperInvariant();
            var entry = bySymbol.GetValueOrDefault(symbol) ?? new ExchangeBalance(symbol, 0);
            bySymbol[symbol] = entry with { Staked = entry.Staked + JsonText.ParseDecimal(s.Amount) };
        }

        return [.. bySymbol.Values.Where(b => b.Total > 0)];
    }

    public async Task<ExchangeTrades> GetTradesAsync(DateTimeOffset from, DateTimeOffset? until, CancellationToken ct)
    {
        var credentials = RequireCredentials();
        var reads = await Task.WhenAll(
            ReadTradesAsync(TradeSide.Buy, credentials, from, until, ct),
            ReadTradesAsync(TradeSide.Sell, credentials, from, until, ct)).ConfigureAwait(false);
        return new ExchangeTrades([.. reads.SelectMany(r => r.Trades)], reads.All(r => r.IsComplete));
    }

    private async Task<ExchangeTrades> ReadTradesAsync(
        TradeSide side, ExchangeCredentials credentials, DateTimeOffset from, DateTimeOffset? until, CancellationToken ct)
    {
        var type = side == TradeSide.Buy ? "buy" : "sell";
        var trades = new List<ExchangeTrade>();
        for (var page = 1; page <= MaxHistoryPages; page++)
        {
            var history = await client.GetHistoryAsync(credentials, type, from, until, page, ct).ConfigureAwait(false);
            trades.AddRange((history.Items ?? []).Where(t => string.Equals(t.Type, type, StringComparison.OrdinalIgnoreCase))
                .Select(t => ToTrade(side, t)).OfType<ExchangeTrade>());
            if (page >= history.TotalPages) return new ExchangeTrades(trades, IsComplete: true);
        }
        return new ExchangeTrades(trades, IsComplete: false);
    }

    /// <summary>Null for a trade against another coin.</summary>
    private static ExchangeTrade? ToTrade(TradeSide side, TransactionDto t)
    {
        var isBuy = side == TradeSide.Buy;
        var (coin, amount, currency, euros) = isBuy
            ? (t.ReceivedCurrency, t.ReceivedAmount, t.SentCurrency, t.SentAmount)
            : (t.SentCurrency, t.SentAmount, t.ReceivedCurrency, t.ReceivedAmount);
        if (!IsEuro(currency) || string.IsNullOrEmpty(coin) || JsonText.ReadTime(t.ExecutedAt) is not { } at) return null;

        var fee = IsEuro(t.FeesCurrency) ? ReadAmount(t.FeesAmount) : 0;
        return new ExchangeTrade(side, coin.ToUpperInvariant(), ReadAmount(amount), ReadAmount(euros) + (isBuy ? fee : -fee), fee, at);
    }

    private static decimal ReadAmount(JsonElement value) => JsonText.ParseDecimal(JsonText.ReadText(value));

    private static bool IsEuro(string? currency) => string.Equals(currency, "EUR", StringComparison.OrdinalIgnoreCase);

    private ExchangeCredentials RequireCredentials() => Credentials
        ?? throw new ExchangeException(ExchangeErrorKind.Unauthorized, "Bitvavo is not connected: no API key is set.");

    public Task VerifyCredentialsAsync(ExchangeCredentials credentials, CancellationToken ct) =>
        client.GetBalanceAsync(credentials, ct);
}
