using CrippledToe.Portfolio.Exchanges;

namespace CrippledToe.Portfolio.Kraken;

/// <summary>Kraken account through an API key that can only read balances and the ledger.</summary>
internal sealed class KrakenConnector(KrakenClient client, IExchangeCredentialStore store) : IKeyedExchangeConnector
{
    public const string ExchangeId = "kraken";

    /// <summary>About 125 trades, within the few calls Kraken allows in a row.</summary>
    public const int MaxLedgerPages = 5;

    private static readonly string[] NeededPermissions = ["query-funds", "query-ledger"];

    // Anything else, also a permission Kraken adds later, could move money.
    private static readonly HashSet<string> HarmlessPermissions =
        new(StringComparer.OrdinalIgnoreCase) { "query-funds", "query-ledger", "query-open-trades", "query-closed-trades", "export-data", "create-ws-token" };

    public string Id => ExchangeId;

    public string DisplayName => "Kraken";

    public bool IsConfigured => store.Find(ExchangeId) is not null;

    public async Task<IReadOnlyList<ExchangeBalance>> GetBalancesAsync(CancellationToken ct)
    {
        var balances = await client.GetBalancesAsync(RequireCredentials(), ct).ConfigureAwait(false);
        return [.. balances
            .Where(b => !string.Equals(b.Key, KrakenAssets.FeeCredits, StringComparison.OrdinalIgnoreCase))
            .Select(b => ToBalance(b.Key, b.Value))
            .GroupBy(b => b.Symbol, StringComparer.Ordinal)
            .Select(g => new ExchangeBalance(g.Key, g.Sum(b => b.Available), g.Sum(b => b.InOrder), g.Sum(b => b.Staked)))
            .Where(b => b.Total > 0)];
    }

    public async Task<ExchangeTrades> GetTradesAsync(DateTimeOffset from, DateTimeOffset? until, CancellationToken ct)
    {
        var credentials = RequireCredentials();
        var entries = new List<LedgerEntryDto>();
        string? cursor = null;
        for (var page = 0; page < MaxLedgerPages; page++)
        {
            var ledger = await client.GetTradeLedgerAsync(credentials, from, until, cursor, ct).ConfigureAwait(false);
            entries.AddRange(ledger.Ledger?.Values ?? Enumerable.Empty<LedgerEntryDto>());
            cursor = ledger.Cursor?.Next;
            if (string.IsNullOrEmpty(cursor)) break;
        }
        return new ExchangeTrades(
            [.. entries.GroupBy(e => e.Refid, StringComparer.Ordinal).Select(g => ToTrade([.. g])).OfType<ExchangeTrade>()],
            IsComplete: string.IsNullOrEmpty(cursor));
    }

    /// <summary>Refuses a key that could trade or withdraw: this app only ever needs to read.</summary>
    public async Task VerifyCredentialsAsync(ExchangeCredentials credentials, CancellationToken ct)
    {
        var permissions = await client.GetPermissionsAsync(credentials, ct).ConfigureAwait(false);
        if (permissions.Any(p => !HarmlessPermissions.Contains(p)))
        {
            throw new ExchangeException(
                ExchangeErrorKind.Unauthorized,
                "This key can do more than read, so it was not saved. Make a new one with only Query Funds and Query Ledger Entries ticked.");
        }
        if (NeededPermissions.Except(permissions, StringComparer.OrdinalIgnoreCase).Any())
        {
            throw new ExchangeException(
                ExchangeErrorKind.Unauthorized,
                "This key can't read enough. Tick both Query Funds and Query Ledger Entries for it on Kraken.");
        }
    }

    private static ExchangeBalance ToBalance(string krakenName, KrakenBalanceDto balance)
    {
        var (ticker, isStaked) = KrakenAssets.Parse(krakenName);
        var total = ReadAmount(balance.Balance);
        if (isStaked) return new ExchangeBalance(ticker, 0, Staked: total);
        var inOrder = Math.Min(ReadAmount(balance.HoldTrade), total);
        return new ExchangeBalance(ticker, total - inOrder, inOrder);
    }

    /// <summary>One side in euros and one in a coin; anything else (a swap, or half a trade) is null.</summary>
    private static ExchangeTrade? ToTrade(IReadOnlyList<LedgerEntryDto> sides)
    {
        var euros = sides.Where(IsEuro).ToList();
        var coins = sides.Where(s => !IsEuro(s) && s.Asset is not (null or KrakenAssets.FeeCredits)).ToList();
        var (euro, coin) = (euros.Sum(BalanceChange), coins.Sum(BalanceChange));
        if (euro == 0 || coin == 0 || Math.Sign(euro) == Math.Sign(coin)) return null;

        var tickers = coins.Select(c => KrakenAssets.Parse(c.Asset!).Ticker).Distinct(StringComparer.Ordinal).ToList();
        if (tickers.Count > 1) return null;
        return new ExchangeTrade(
            euro < 0 ? TradeSide.Buy : TradeSide.Sell,
            tickers[0],
            Math.Abs(coin),
            Math.Abs(euro),
            euros.Sum(e => ReadAmount(e.Fee)),
            KrakenClient.ReadSeconds(coins[0].Time));
    }

    /// <summary>What the entry did to the balance: Kraken lists the fee apart.</summary>
    private static decimal BalanceChange(LedgerEntryDto side) => ReadAmount(side.Amount) - ReadAmount(side.Fee);

    private static bool IsEuro(LedgerEntryDto side) => side.Asset is { } asset && KrakenAssets.Parse(asset).Ticker == PortfolioService.CashSymbol;

    private static decimal ReadAmount(System.Text.Json.JsonElement value) => JsonText.ParseDecimal(JsonText.ReadText(value));

    private ExchangeCredentials RequireCredentials() => store.Find(ExchangeId)
        ?? throw new ExchangeException(ExchangeErrorKind.Unauthorized, "Kraken is not connected: no API key is set.");
}
