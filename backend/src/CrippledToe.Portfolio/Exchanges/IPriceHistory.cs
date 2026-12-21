namespace CrippledToe.Portfolio.Exchanges;

/// <summary>How far back a price chart reaches.</summary>
public enum HistoryRange
{
    Day,
    Week,
    Month,
    Year,
}

public static class HistoryRanges
{
    /// <summary>The label the API uses: <c>1D</c>, <c>1W</c>, <c>1M</c> or <c>1Y</c>.</summary>
    public static string Label(this HistoryRange range) => range switch
    {
        HistoryRange.Day => "1D",
        HistoryRange.Week => "1W",
        HistoryRange.Month => "1M",
        _ => "1Y",
    };

    public static bool TryParse(string? label, out HistoryRange range)
    {
        foreach (var candidate in Enum.GetValues<HistoryRange>())
        {
            if (string.Equals(candidate.Label(), label, StringComparison.OrdinalIgnoreCase))
            {
                range = candidate;
                return true;
            }
        }
        range = default;
        return false;
    }
}

/// <summary>A coin's closing euro price at the start of a candle.</summary>
public sealed record PricePoint(DateTimeOffset Time, decimal PriceEur);

/// <summary>Price charts per coin. Bitvavo's public candles for now.</summary>
public interface IPriceHistory
{
    /// <summary>
    /// Euro prices over <paramref name="range"/>, oldest first; empty when the coin has no euro market.
    /// Throws <see cref="ExchangeException"/> when the prices can't be fetched.
    /// </summary>
    Task<IReadOnlyList<PricePoint>> GetHistoryAsync(string symbol, HistoryRange range, CancellationToken ct);
}
