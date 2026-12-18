using System.Net;
using System.Text.RegularExpressions;

namespace CrippledToe.News.Parsing;

/// <summary>Turns feed HTML into short plain text.</summary>
internal static partial class TextCleaner
{
    public const int MaxSummaryLength = 400;

    public static string ToPlainText(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return "";
        var text = Tags().Replace(html, " ");
        // Some feeds double-encode ("&amp;#039;"), so decode until nothing changes.
        for (var i = 0; i < 3; i++)
        {
            var decoded = WebUtility.HtmlDecode(text);
            if (decoded == text) break;
            text = decoded;
        }
        return Spaces().Replace(text, " ").Trim();
    }

    public static string? ToSummary(string? html)
    {
        // Drop "The post X appeared first on Y." footers that WordPress feeds add.
        var text = AppearedFirst().Replace(ToPlainText(html), "").Trim();
        if (text.Length == 0) return null;
        if (text.Length <= MaxSummaryLength) return text;
        var cut = text.LastIndexOf(' ', MaxSummaryLength);
        return text[..(cut > MaxSummaryLength / 2 ? cut : MaxSummaryLength)].TrimEnd(',', ';', ':', ' ') + "…";
    }

    [GeneratedRegex(@"<[^>]*>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"The post .{1,300}? appeared first on .{1,100}?\.?$", RegexOptions.IgnoreCase)]
    private static partial Regex AppearedFirst();
}
