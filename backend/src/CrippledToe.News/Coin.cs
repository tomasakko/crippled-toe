using CrippledToe.Core;

namespace CrippledToe.News;

/// <summary>A coin the reader collects news for.</summary>
/// <param name="Symbol">Ticker, e.g. "BTC". Matched in headlines only in upper case ("BTC", "$BTC").</param>
/// <param name="Name">Full name, e.g. "Bitcoin". Matched case-insensitively as a whole word.</param>
/// <param name="Aliases">Other names that count as a mention, e.g. "Ether" for ETH.</param>
/// <param name="GoogleNewsQuery">Search query for Google News. Defaults to the quoted name.</param>
public sealed record Coin(
    string Symbol,
    string Name,
    IReadOnlyList<string>? Aliases = null,
    string? GoogleNewsQuery = null)
{
    public IReadOnlyList<string> Aliases { get; init; } = Aliases ?? [];

    public string GoogleNewsQuery { get; init; } = GoogleNewsQuery ?? $"\"{Name}\"";

    /// <summary>A display key like "Bitcoin (BTC)".</summary>
    public string Label => $"{Name} ({Symbol})";
}

/// <summary>Coins with known names and aliases, so callers can pass just a ticker.</summary>
public static class KnownCoins
{
    public static readonly IReadOnlyList<Coin> All =
    [
        new("BTC", "Bitcoin"),
        new("ETH", "Ethereum", ["Ether"]),
        new("SOL", "Solana"),
        new("ADA", "Cardano"),
        new("XRP", "XRP", ["Ripple"], "\"XRP\""),
        new("KAS", "Kaspa"),
        new("DOGE", "Dogecoin"),
        new("LINK", "Chainlink"),
        new("HBAR", "Hedera"),
        new("LTC", "Litecoin"),
        new("SUI", "Sui", GoogleNewsQuery: "\"Sui\" crypto"),
    ];

    /// <summary>The known coin for a ticker, or a bare coin named after the ticker.</summary>
    public static Coin Find(string symbol)
    {
        var upper = symbol.Trim().ToUpperInvariant();
        return All.FirstOrDefault(c => c.Symbol == upper) ?? new Coin(upper, upper);
    }

    /// <summary>True for a plausible ticker such as "BTC" or "eth": 1 to 15 letters or digits.</summary>
    public static bool IsTicker(string? symbol) => Ticker.IsValid(symbol);
}
