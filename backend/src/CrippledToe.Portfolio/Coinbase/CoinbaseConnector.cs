using System.Text.Json;
using CrippledToe.Portfolio.Exchanges;

namespace CrippledToe.Portfolio.Coinbase;

/// <summary>Coinbase account through an API key that can only view.</summary>
internal sealed class CoinbaseConnector(CoinbaseClient client, IExchangeCredentialStore store) : IKeyedExchangeConnector
{
    public const string ExchangeId = "coinbase";

    /// <summary>Enough for every coin Coinbase lists, and for a month of personal buying per coin.</summary>
    public const int MaxPages = 5;

    private const string StakedAccount = "ACCOUNT_TYPE_STAKED_FUNDS";

    /// <summary>A coin buy in the Coinbase app, by card, bank or euro balance.</summary>
    private const string SimpleBuy = "buy";

    private static readonly HashSet<string> UndoneStatuses = new(StringComparer.OrdinalIgnoreCase) { "canceled", "expired", "failed" };

    public string Id => ExchangeId;

    public string DisplayName => "Coinbase";

    public bool IsConfigured => store.Find(ExchangeId) is not null;

    public async Task<IReadOnlyList<ExchangeBalance>> GetBalancesAsync(CancellationToken ct)
    {
        var credentials = RequireCredentials();
        var permissions = await client.GetPermissionsAsync(credentials, ct).ConfigureAwait(false);
        var positions = await client.GetPositionsAsync(RequirePortfolio(permissions), credentials, ct).ConfigureAwait(false);
        return [.. positions
            .Where(p => !string.IsNullOrEmpty(p.Asset))
            .GroupBy(p => p.Asset!.ToUpperInvariant(), StringComparer.Ordinal)
            .Select(g => new ExchangeBalance(
                g.Key,
                Available: g.Where(p => p.AccountType != StakedAccount).Sum(p => ReadAmount(p.Total)),
                Staked: g.Where(p => p.AccountType == StakedAccount).Sum(p => ReadAmount(p.Total))))
            .Where(b => b.Total > 0)];
    }

    public async Task<IReadOnlyList<ExchangeBuy>> GetBuysAsync(DateTimeOffset since, CancellationToken ct)
    {
        var credentials = RequireCredentials();
        var accounts = await ReadPagesAsync(
            after => client.GetAccountsAsync(after, credentials, ct), a => a.Id, _ => true).ConfigureAwait(false);

        // Coinbase keeps an empty account for every coin it lists; only the ones in use can hold a buy.
        var used = accounts.Where(a => a.Id is not null && !IsEuro(a.Balance) && (ReadAmount(a.Balance) > 0 || a.UpdatedAt >= since));
        var transactions = await Task.WhenAll(used.Select(a => ReadPagesAsync(
            after => client.GetTransactionsAsync(a.Id!, after, credentials, ct), t => t.Id, t => t.CreatedAt >= since))).ConfigureAwait(false);
        return [.. transactions.SelectMany(t => t).Select(ToBuy).OfType<ExchangeBuy>()];
    }

    /// <summary>Refuses a key that could trade or send coins: this app only ever needs to read.</summary>
    public async Task VerifyCredentialsAsync(ExchangeCredentials credentials, CancellationToken ct)
    {
        var permissions = await client.GetPermissionsAsync(credentials, ct).ConfigureAwait(false);
        if (permissions.CanTrade || permissions.CanTransfer)
        {
            throw new ExchangeException(
                ExchangeErrorKind.Unauthorized,
                "This key can do more than read, so it was not saved. Make a new one with only View ticked.");
        }
        if (!permissions.CanView)
        {
            throw new ExchangeException(ExchangeErrorKind.Unauthorized, "This key can't read your balance. Tick View for it on Coinbase.");
        }
        await client.GetPositionsAsync(RequirePortfolio(permissions), credentials, ct).ConfigureAwait(false);
    }

    /// <summary>Items of a newest-first list, up to the first one that <paramref name="isWanted"/> turns down.</summary>
    private static async Task<List<T>> ReadPagesAsync<T>(Func<string?, Task<PageDto<T>>> readPage, Func<T, string?> idOf, Func<T, bool> isWanted)
    {
        var items = new List<T>();
        string? after = null;
        for (var page = 0; page < MaxPages; page++)
        {
            var answer = await readPage(after).ConfigureAwait(false);
            if (answer.Data is not { Count: > 0 } found) break;
            var wanted = found.TakeWhile(isWanted).ToList();
            items.AddRange(wanted);
            after = idOf(found[^1]);
            if (wanted.Count < found.Count || after is null || string.IsNullOrEmpty(answer.Pagination?.NextUri)) break;
        }
        return items;
    }

    /// <summary>A buy paid in euros; anything else (a sale, a swap, a deposit) is null.</summary>
    private static ExchangeBuy? ToBuy(TransactionDto transaction)
    {
        var received = ReadAmount(transaction.Amount);
        if (received <= 0 || !IsEuro(transaction.Worth) || UndoneStatuses.Contains(transaction.Status ?? "")) return null;

        var fill = transaction.Fill;
        var isEuroOrder = fill is not null
            && string.Equals(fill.Side, "BUY", StringComparison.OrdinalIgnoreCase)
            && fill.ProductId?.EndsWith($"-{PortfolioService.CashSymbol}", StringComparison.OrdinalIgnoreCase) == true;
        if (transaction.Type != SimpleBuy && !isEuroOrder) return null;

        // An order's fee is listed next to its worth; a simple buy shows one amount.
        var fee = isEuroOrder ? ReadAmount(fill!.Commission) : 0;
        return new ExchangeBuy(transaction.Amount!.Currency!.ToUpperInvariant(), ReadAmount(transaction.Worth) + fee, transaction.CreatedAt);
    }

    private static bool IsEuro(MoneyDto? money) => string.Equals(money?.Currency, PortfolioService.CashSymbol, StringComparison.OrdinalIgnoreCase);

    private static decimal ReadAmount(MoneyDto? money) => money is null ? 0 : ReadAmount(money.Amount);

    private static decimal ReadAmount(JsonElement value) => JsonText.ParseDecimal(JsonText.ReadText(value));

    private static string RequirePortfolio(KeyPermissionsDto permissions) => permissions.PortfolioId is { Length: > 0 } id
        ? id
        : throw new ExchangeException(ExchangeErrorKind.BadResponse, "Coinbase didn't say which portfolio this key belongs to.");

    private ExchangeCredentials RequireCredentials() => store.Find(ExchangeId)
        ?? throw new ExchangeException(ExchangeErrorKind.Unauthorized, "Coinbase is not connected: no API key is set.");
}
