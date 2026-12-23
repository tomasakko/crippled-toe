using CrippledToe.Portfolio.Bitvavo;
using CrippledToe.Portfolio.Kraken;

namespace CrippledToe.Portfolio.Exchanges;

/// <summary>Prices from Bitvavo, and from Kraken for the coins Bitvavo doesn't sell. Both are public: no key needed.</summary>
internal sealed class ExchangePrices(BitvavoPriceSource bitvavo, KrakenPriceSource kraken) : IPriceSource, IPriceHistory
{
    public async Task<IReadOnlyDictionary<string, CoinQuote>> GetQuotesAsync(IReadOnlyCollection<string> symbols, CancellationToken ct)
    {
        var quotes = await bitvavo.GetQuotesAsync(symbols, ct).ConfigureAwait(false);
        var missing = symbols.Where(s => !quotes.ContainsKey(s)).ToList();
        if (missing.Count == 0) return quotes;

        var more = await kraken.GetQuotesAsync(missing, ct).ConfigureAwait(false);
        return quotes.Concat(more).ToDictionary(StringComparer.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlyList<PricePoint>> GetHistoryAsync(string symbol, HistoryRange range, CancellationToken ct) =>
        await bitvavo.IsListedAsync(symbol, ct).ConfigureAwait(false)
            ? await bitvavo.GetHistoryAsync(symbol, range, ct).ConfigureAwait(false)
            : await kraken.GetHistoryAsync(symbol, range, ct).ConfigureAwait(false);
}
