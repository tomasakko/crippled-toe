using System.Globalization;
using System.Text.RegularExpressions;

namespace CrippledToe.News.Parsing;

/// <summary>Parses the date formats feeds use: RFC 822 (RSS) and ISO 8601 (Atom, Dublin Core).</summary>
internal static partial class FeedDate
{
    private static readonly Dictionary<string, string> Zones = new(StringComparer.OrdinalIgnoreCase)
    {
        ["UT"] = "+0000",
        ["UTC"] = "+0000",
        ["GMT"] = "+0000",
        ["Z"] = "+0000",
        ["EST"] = "-0500",
        ["EDT"] = "-0400",
        ["CST"] = "-0600",
        ["CDT"] = "-0500",
        ["MST"] = "-0700",
        ["MDT"] = "-0600",
        ["PST"] = "-0800",
        ["PDT"] = "-0700",
        ["CET"] = "+0100",
        ["CEST"] = "+0200",
        ["BST"] = "+0100",
    };

    // The weekday is stripped before parsing: feeds sometimes get it wrong, and it adds nothing.
    private static readonly string[] Rfc822Formats =
    [
        "d MMM yyyy H:m:s zzz", "d MMM yyyy H:m zzz",
        "d MMM yy H:m:s zzz", "d MMM yy H:m zzz",
    ];

    public static DateTimeOffset? TryParse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var text = value.Trim();

        if (DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AllowWhiteSpaces, out var iso)
            && !TrailingZone().IsMatch(text))
        {
            return iso.ToUniversalTime();
        }

        // RFC 822: swap a zone name for an offset, and "+0000" for "+00:00" so "zzz" reads it.
        var match = TrailingZone().Match(text);
        if (match.Success)
        {
            var zone = match.Groups[1].Value;
            var offset = Zones.TryGetValue(zone, out var o) ? o : zone;
            if (offset.Length == 5) offset = offset[..3] + ":" + offset[3..];
            text = text[..match.Index] + " " + offset;
        }
        text = Weekday().Replace(text, "");

        return DateTimeOffset.TryParseExact(text, Rfc822Formats, CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces, out var rfc)
            ? rfc.ToUniversalTime()
            : null;
    }

    [GeneratedRegex(@"^[A-Za-z]{3,9},?\s*")]
    private static partial Regex Weekday();

    // A trailing " GMT", " EST" or " +0000" style zone (RFC 822), not an ISO "+00:00".
    [GeneratedRegex(@"\s+([A-Za-z]{1,4}|[+-]\d{4})$")]
    private static partial Regex TrailingZone();
}
