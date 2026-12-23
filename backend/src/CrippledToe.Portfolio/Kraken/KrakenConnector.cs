using CrippledToe.Portfolio.Exchanges;

namespace CrippledToe.Portfolio.Kraken;

/// <summary>Kraken account through an API key that can only read balances and the ledger.</summary>
internal sealed class KrakenConnector(KrakenClient client, IExchangeCredentialStore store) : IKeyedExchangeConnector
{
    public const string ExchangeId = "kraken";

    /// <summary>Enough for a month of personal buying, within the few calls Kraken allows in a row.</summary>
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

    public async Task<IReadOnlyList<ExchangeBuy>> GetBuysAsync(DateTimeOffset since, CancellationToken ct)
    {
        var credentials = RequireCredentials();
        var entries = new List<LedgerEntryDto>();
        string? cursor = null;
        for (var page = 0; page < MaxLedgerPages; page++)
        {
            var ledger = await client.GetTradeLedgerAsync(credentials, since, cursor, ct).ConfigureAwait(false);
            entries.AddRange(ledger.Ledger?.Values ?? Enumerable.Empty<LedgerEntryDto>());
            cursor = ledger.Cursor?.Next;
            if (string.IsNullOrEmpty(cursor)) break;
        }
        return [.. entries.GroupBy(e => e.Refid, StringComparer.Ordinal).Select(g => ToBuy([.. g])).OfType<ExchangeBuy>()];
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

    /// <summary>A buy pays euros and receives a coin; anything else (a sale, a swap) is null.</summary>
    private static ExchangeBuy? ToBuy(IReadOnlyList<LedgerEntryDto> sides)
    {
        var paid = sides.Where(s => IsEuro(s) && ReadAmount(s.Amount) < 0).ToList();
        var received = sides.FirstOrDefault(s => !IsEuro(s) && ReadAmount(s.Amount) > 0);
        if (paid.Count == 0 || received?.Asset is null) return null;
        return new ExchangeBuy(
            KrakenAssets.Parse(received.Asset).Ticker,
            paid.Sum(p => ReadAmount(p.Fee) - ReadAmount(p.Amount)),
            KrakenClient.ReadSeconds(received.Time));
    }

    private static bool IsEuro(LedgerEntryDto side) => side.Asset is { } asset && KrakenAssets.Parse(asset).Ticker == PortfolioService.CashSymbol;

    private static decimal ReadAmount(System.Text.Json.JsonElement value) => JsonText.ParseDecimal(JsonText.ReadText(value));

    private ExchangeCredentials RequireCredentials() => store.Find(ExchangeId)
        ?? throw new ExchangeException(ExchangeErrorKind.Unauthorized, "Kraken is not connected: no API key is set.");
}
