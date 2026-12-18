using System.Text.RegularExpressions;

namespace CrippledToe.News.Processing;

/// <summary>Merges the same story found in more than one feed.</summary>
/// <remarks>
/// Two articles are the same story when their cleaned URLs match, or when their headlines share
/// at least the given share of words (or one is a cut-off copy of the other). Google News links are redirects, so for those only the
/// headline can match. The copy with a summary (a publisher feed) wins; coins and found-via merge.
/// </remarks>
internal static partial class Deduplicator
{
    public static List<NewsArticle> Merge(IEnumerable<NewsArticle> articles, double titleSimilarity)
    {
        var kept = new List<(NewsArticle Article, string Url, HashSet<string> Words)>();

        // Articles with a summary first, so they become the copy that is kept.
        foreach (var article in articles.OrderBy(a => a.Summary is null).ThenBy(a => a.PublishedAt))
        {
            var url = NormalizeUrl(article.Url);
            var words = TitleWords(article.Title);
            var match = kept.FindIndex(k => k.Url == url || Similarity(k.Words, words) >= titleSimilarity);
            if (match < 0)
            {
                kept.Add((article, url, words));
                continue;
            }

            var existing = kept[match];
            kept[match] = existing with
            {
                Article = existing.Article with
                {
                    Coins = existing.Article.Coins.Union(article.Coins).ToList(),
                    FoundVia = existing.Article.FoundVia.Union(article.FoundVia).ToList(),
                },
            };
        }

        return kept.Select(k => k.Article).ToList();
    }

    internal static string NormalizeUrl(Uri url)
    {
        var query = string.Join("&", url.Query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => !p.StartsWith("utm_", StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.Ordinal));
        var path = url.AbsolutePath.TrimEnd('/');
        return $"{url.Host.ToLowerInvariant().Replace("www.", "", StringComparison.Ordinal)}{path}{(query.Length > 0 ? "?" + query : "")}";
    }

    internal static HashSet<string> TitleWords(string title) =>
        Words().Matches(title.ToLowerInvariant()).Select(m => m.Value).ToHashSet();

    /// <summary>
    /// Jaccard overlap of the two word sets. A long headline that sits almost whole inside the other
    /// (a feed cut it short: "... Optimism 'Surging' Ar") also counts as a match.
    /// </summary>
    internal static double Similarity(HashSet<string> a, HashSet<string> b)
    {
        if (a.Count == 0 || b.Count == 0) return 0;
        var shared = a.Count(b.Contains);
        var jaccard = (double)shared / (a.Count + b.Count - shared);
        var shorter = Math.Min(a.Count, b.Count);
        return shorter >= MinWordsForContainment && shared >= shorter - 1 ? Math.Max(jaccard, 1.0) : jaccard;
    }

    private const int MinWordsForContainment = 8;

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Words();
}
