namespace CrippledToe.Portfolio.Exchanges;

/// <summary>Euro prices and period changes for coins. From Bitvavo, or Kraken for coins Bitvavo doesn't sell.</summary>
public interface IPriceSource
{
    /// <summary>
    /// Quotes for the given symbols. A symbol without a euro market is left out of the result.
    /// Throws <see cref="ExchangeException"/> when no prices can be fetched at all.
    /// </summary>
    Task<IReadOnlyDictionary<string, CoinQuote>> GetQuotesAsync(IReadOnlyCollection<string> symbols, CancellationToken ct);
}

/// <summary>Latest euro price of a coin and how it moved. A change is null when there's no data that far back.</summary>
/// <param name="Change1DPercent">Change over the last 24 hours, in percent (−3.2 means −3.2%).</param>
/// <param name="Change1WPercent">Change over the last 7 days, in percent.</param>
/// <param name="Change1YPercent">Change over the last 365 days, in percent.</param>
/// <param name="IsOnBitvavo">False when Bitvavo doesn't sell this coin, so picks leave it alone.</param>
public sealed record CoinQuote(
    string Symbol,
    string Name,
    decimal PriceEur,
    decimal? Change1DPercent,
    decimal? Change1WPercent,
    decimal? Change1YPercent,
    bool IsOnBitvavo = true);
