using System.Text.RegularExpressions;

namespace CrippledToe.Portfolio.Kraken;

/// <summary>Turns Kraken's own asset names (<c>XXBT</c>, <c>ZEUR</c>, <c>DOT28.S</c>) into normal tickers.</summary>
internal static partial class KrakenAssets
{
    private const string EuroPairSuffix = "/EUR";

    /// <summary>Kraken's credits for trading fees; not money and not a coin.</summary>
    public const string FeeCredits = "KFEE";

    // Only Kraken's oldest assets have an X or Z in front; newer ones already use their ticker.
    private static readonly Dictionary<string, string> TickerByKrakenName = new(StringComparer.OrdinalIgnoreCase)
    {
        ["XXBT"] = "BTC",
        ["XBT"] = "BTC",
        ["XXDG"] = "DOGE",
        ["XDG"] = "DOGE",
        ["XETH"] = "ETH",
        ["ETH2"] = "ETH",
        ["XETC"] = "ETC",
        ["XLTC"] = "LTC",
        ["XMLN"] = "MLN",
        ["XREP"] = "REP",
        ["XXLM"] = "XLM",
        ["XXMR"] = "XMR",
        ["XXRP"] = "XRP",
        ["XZEC"] = "ZEC",
        ["ZEUR"] = "EUR",
        ["ZUSD"] = "USD",
        ["ZGBP"] = "GBP",
        ["ZCAD"] = "CAD",
        ["ZAUD"] = "AUD",
        ["ZJPY"] = "JPY",
    };

    /// <summary>The ticker, and whether these units are staked or locked in a reward product.</summary>
    public static (string Ticker, bool IsStaked) Parse(string krakenName)
    {
        var parts = krakenName.Split('.', 2);
        // S = staked, P = parachain, M = opt-in rewards, B = yield. F earns by itself but can still be traded.
        var isStaked = parts.Length == 2 && parts[1].ToUpperInvariant() is "S" or "P" or "M" or "B";
        var name = LockedStake().IsMatch(krakenName) ? parts[0][..^2] : parts[0];
        return (TickerByKrakenName.GetValueOrDefault(name) ?? name.ToUpperInvariant(), isStaked);
    }

    public static string EuroPairOf(string ticker) => ticker.ToUpperInvariant() + EuroPairSuffix;

    /// <summary>The coin in a pair like <c>BTC/EUR</c>; null for pairs in another currency.</summary>
    public static string? CoinOfEuroPair(string? pair) =>
        pair?.EndsWith(EuroPairSuffix, StringComparison.Ordinal) == true ? pair[..^EuroPairSuffix.Length] : null;

    /// <summary>A stake locked for a number of days, e.g. <c>DOT28.S</c>.</summary>
    [GeneratedRegex(@"^[A-Z]+\d{2}\.S$", RegexOptions.IgnoreCase)]
    private static partial Regex LockedStake();
}
