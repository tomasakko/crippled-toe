using System.Text.Json;
using CrippledToe.Portfolio.Exchanges;

namespace CrippledToe.Portfolio.Coinbase;

/// <summary>Coinbase account through an API key that can only view.</summary>
internal sealed class CoinbaseConnector(CoinbaseClient client, IExchangeCredentialStore store) : IKeyedExchangeConnector
{
    public const string ExchangeId = "coinbase";

    /// <summary>Enough for every coin Coinbase lists, and for 1,000 transactions per coin.</summary>
    public const int MaxPages = 10;

    private const int ParallelAccountReads = 4;

    private const string StakedAccount = "ACCOUNT_TYPE_STAKED_FUNDS";

    /// <summary>A coin bought or sold in the Coinbase app, by card, bank or euro balance.</summary>
    private static readonly HashSet<string> SimpleTrades = new(StringComparer.Ordinal) { "buy", "sell" };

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

    public async Task<ExchangeTrades> GetTradesAsync(DateTimeOffset from, DateTimeOffset? until, CancellationToken ct)
    {
        var credentials = RequireCredentials();
        var accounts = await ReadPagesAsync(
            after => client.GetAccountsAsync(after, credentials, ct), a => a.Id, _ => true).ConfigureAwait(false);

        // Coinbase keeps an empty account for every coin it lists; only the ones in use can hold a trade.
        var used = accounts.Items.Where(a => a.Id is not null && !IsEuro(a.Balance) && (ReadAmount(a.Balance) > 0 || a.UpdatedAt >= from));
        using var gate = new SemaphoreSlim(ParallelAccountReads);
        var reads = await Task.WhenAll(used.Select(async account =>
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                return await ReadPagesAsync(
                    after => client.GetTransactionsAsync(account.Id!, after, credentials, ct), t => t.Id, t => t.CreatedAt >= from).ConfigureAwait(false);
            }
            finally
            {
                gate.Release();
            }
        })).ConfigureAwait(false);
        return new ExchangeTrades(
            [.. reads.SelectMany(r => r.Items).Select(ToTrade).OfType<ExchangeTrade>()],
            accounts.IsComplete && reads.All(r => r.IsComplete));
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
    private static async Task<(List<T> Items, bool IsComplete)> ReadPagesAsync<T>(
        Func<string?, Task<PageDto<T>>> readPage, Func<T, string?> idOf, Func<T, bool> isWanted)
    {
        var items = new List<T>();
        string? after = null;
        for (var page = 0; page < MaxPages; page++)
        {
            var answer = await readPage(after).ConfigureAwait(false);
            if (answer.Data is not { Count: > 0 } found) return (items, true);
            var wanted = found.TakeWhile(isWanted).ToList();
            items.AddRange(wanted);
            after = idOf(found[^1]);
            if (wanted.Count < found.Count || after is null || string.IsNullOrEmpty(answer.Pagination?.NextUri)) return (items, true);
        }
        return (items, false);
    }

    /// <summary>A coin traded for euros; anything else (a swap, a deposit) is null.</summary>
    private static ExchangeTrade? ToTrade(TransactionDto transaction)
    {
        var amount = ReadAmount(transaction.Amount);
        if (amount == 0 || !IsEuro(transaction.Worth) || UndoneStatuses.Contains(transaction.Status ?? "")) return null;

        var isEuroOrder = transaction.Fill?.ProductId?.EndsWith($"-{PortfolioService.CashSymbol}", StringComparison.OrdinalIgnoreCase) == true;
        if (!isEuroOrder && !SimpleTrades.Contains(transaction.Type ?? "")) return null;

        // An order's fee is listed next to its worth; a simple trade shows one amount.
        decimal? fee = isEuroOrder ? ReadAmount(transaction.Fill!.Commission) : null;
        var side = amount > 0 ? TradeSide.Buy : TradeSide.Sell;
        var worth = Math.Abs(ReadAmount(transaction.Worth));
        return new ExchangeTrade(
            side,
            transaction.Amount!.Currency!.ToUpperInvariant(),
            Math.Abs(amount),
            side == TradeSide.Buy ? worth + (fee ?? 0) : worth - (fee ?? 0),
            fee,
            transaction.CreatedAt);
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
