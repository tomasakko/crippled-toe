using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Logging;

namespace CrippledToe.Portfolio;

/// <summary>Builds the portfolio: balances from every connected source, merged per coin, valued in euros.</summary>
public interface IPortfolioService
{
    Task<PortfolioSnapshot> GetPortfolioAsync(CancellationToken ct);

    /// <summary>Buys with euros since <paramref name="since"/> on every connected source.</summary>
    Task<BuyHistory> GetBuysAsync(DateTimeOffset since, CancellationToken ct);
}

/// <param name="Warnings">Sources whose history could not be read; their buys are missing.</param>
public sealed record BuyHistory(IReadOnlyList<ExchangeBuy> Buys, IReadOnlyList<string> Warnings);

internal sealed partial class PortfolioService(
    IEnumerable<IExchangeConnector> connectors,
    IPriceSource prices,
    TimeProvider clock,
    ILogger<PortfolioService> logger) : IPortfolioService
{
    public const string CashSymbol = "EUR";

    public async Task<PortfolioSnapshot> GetPortfolioAsync(CancellationToken ct)
    {
        // A wallet network without addresses is not worth a "not connected" line; an exchange without a key is.
        var shown = connectors.Where(c => c.IsConfigured || c is IKeyedExchangeConnector);
        var reads = await Task.WhenAll(shown.Select(c => ReadSourceAsync(c, ct))).ConfigureAwait(false);
        var statuses = reads.Select(r => r.Status).ToList();
        var balances = reads.SelectMany(r => r.Balances.Select(b => (Source: r.Status.Id, Balance: b))).ToList();

        var cash = balances.Where(b => IsCash(b.Balance.Symbol)).Sum(b => b.Balance.Total);
        var coins = balances
            .Where(b => !IsCash(b.Balance.Symbol))
            .GroupBy(b => b.Balance.Symbol.ToUpperInvariant())
            .ToList();

        var warnings = new List<string>();
        IReadOnlyDictionary<string, CoinQuote> quotes = new Dictionary<string, CoinQuote>();
        if (coins.Count > 0)
        {
            try
            {
                quotes = await prices.GetQuotesAsync([.. coins.Select(g => g.Key)], ct).ConfigureAwait(false);
            }
            catch (ExchangeException ex)
            {
                LogPricesFailed(logger, ex.Kind, ex.Message);
                warnings.Add("Prices are unavailable right now, so values are missing. " + ex.Message);
            }
        }

        var holdings = coins.Select(g =>
            {
                var quote = quotes.GetValueOrDefault(g.Key);
                var amount = g.Sum(b => b.Balance.Total);
                return new HoldingDto(
                    Symbol: g.Key,
                    Name: quote?.Name ?? g.Key,
                    Amount: amount,
                    Available: g.Sum(b => b.Balance.Available),
                    InOrder: g.Sum(b => b.Balance.InOrder),
                    Staked: g.Sum(b => b.Balance.Staked),
                    PriceEur: quote?.PriceEur,
                    ValueEur: quote is null ? null : Math.Round(amount * quote.PriceEur, 2),
                    Change1DPercent: quote?.Change1DPercent,
                    Change1WPercent: quote?.Change1WPercent,
                    Change1YPercent: quote?.Change1YPercent,
                    Sources: [.. g.Select(b => b.Source).Distinct()]);
            })
            .OrderBy(h => h.ValueEur is null)
            .ThenByDescending(h => h.ValueEur)
            .ThenBy(h => h.Symbol, StringComparer.Ordinal)
            .ToList();

        if (quotes.Count > 0 && holdings.Any(h => h.PriceEur is null))
        {
            warnings.Add("Some coins have no euro price on Bitvavo or Kraken, so they are not in the total.");
        }

        var total = holdings.Sum(h => h.ValueEur ?? 0) + cash;
        return new PortfolioSnapshot("EUR", clock.GetUtcNow(), Math.Round(total, 2), Math.Round(cash, 2), holdings, statuses, warnings);
    }

    public async Task<BuyHistory> GetBuysAsync(DateTimeOffset since, CancellationToken ct)
    {
        var warnings = new List<string>();
        var reads = connectors.Where(c => c.IsConfigured).Select(async c =>
        {
            try
            {
                return await c.GetBuysAsync(since, ct).ConfigureAwait(false);
            }
            catch (ExchangeException ex)
            {
                LogSourceFailed(logger, c.Id, ex.Kind, ex.Message);
                lock (warnings) warnings.Add($"Your {c.DisplayName} buys could not be read ({ex.Message}), so they don't count against the budget.");
                return [];
            }
        });
        var buys = await Task.WhenAll(reads).ConfigureAwait(false);
        return new BuyHistory([.. buys.SelectMany(b => b)], warnings);
    }

    /// <summary>Balances of one source, read alongside the others so a slow exchange doesn't hold up the rest.</summary>
    private async Task<(ExchangeStatusDto Status, IReadOnlyList<ExchangeBalance> Balances)> ReadSourceAsync(
        IExchangeConnector connector, CancellationToken ct)
    {
        if (!connector.IsConfigured)
        {
            return (new ExchangeStatusDto(connector.Id, connector.DisplayName, ExchangeState.NotConfigured, null, null), []);
        }
        try
        {
            var balances = await connector.GetBalancesAsync(ct).ConfigureAwait(false);
            return (new ExchangeStatusDto(connector.Id, connector.DisplayName, ExchangeState.Connected, clock.GetUtcNow(), null), balances);
        }
        catch (ExchangeException ex)
        {
            LogSourceFailed(logger, connector.Id, ex.Kind, ex.Message);
            return (new ExchangeStatusDto(connector.Id, connector.DisplayName, ExchangeState.Error, null, ex.Message), []);
        }
    }

    private static bool IsCash(string symbol) => string.Equals(symbol, CashSymbol, StringComparison.OrdinalIgnoreCase);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Portfolio source {Source} failed ({Kind}): {Reason}")]
    private static partial void LogSourceFailed(ILogger logger, string source, ExchangeErrorKind kind, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Prices failed ({Kind}): {Reason}")]
    private static partial void LogPricesFailed(ILogger logger, ExchangeErrorKind kind, string reason);
}
