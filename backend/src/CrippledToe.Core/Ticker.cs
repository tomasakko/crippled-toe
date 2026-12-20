using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace CrippledToe.Core;

/// <summary>Coin tickers as the API accepts them: 1 to 15 letters or digits, any case.</summary>
public static partial class Ticker
{
    /// <summary>True for a valid ticker; <paramref name="symbol"/> is then trimmed and upper case.</summary>
    public static bool TryNormalize(string? raw, [NotNullWhen(true)] out string? symbol)
    {
        var upper = raw?.Trim().ToUpperInvariant() ?? "";
        symbol = Pattern().IsMatch(upper) ? upper : null;
        return symbol is not null;
    }

    public static bool IsValid(string? raw) => TryNormalize(raw, out _);

    [GeneratedRegex("^[A-Z0-9]{1,15}$")]
    private static partial Regex Pattern();
}
