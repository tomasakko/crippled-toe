using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Logging;

namespace CrippledToe.Portfolio;

/// <summary>Builds the portfolio: balances from every connected source, merged per coin, valued in euros.</summary>
public interface IPortfolioService
{
    Task<PortfolioSnapshot> GetPortfolioAsync(CancellationToken ct);
}

internal sealed partial class PortfolioService(
    IEnumerable<IExchangeConnector> connectors,
    IPriceSource prices,
    TimeProvider clock,
    ILogger<PortfolioService> logger) : IPortfolioService
{
    public const string CashSymbol = "EUR";

    public async Task<PortfolioSnapshot> GetPortfolioAsync(CancellationToken ct)
    {
        var reads = await Task.WhenAll(connectors.Select(c => ReadSourceAsync(c, ct))).ConfigureAwait(false);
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
            warnings.Add("Some coins have no euro price on Bitvavo, so they are not in the total.");
        }

        var total = holdings.Sum(h => h.ValueEur ?? 0) + cash;
        return new PortfolioSnapshot("EUR", clock.GetUtcNow(), Math.Round(total, 2), Math.Round(cash, 2), holdings, statuses, warnings);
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
