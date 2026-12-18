using Microsoft.Extensions.Options;

namespace CrippledToe.News.Sources;

/// <summary>
/// One Google News RSS search per coin. Covers mainstream outlets (Reuters, Bloomberg) and small coins
/// that crypto publishers skip. Headlines only, and links are news.google.com redirects.
/// Not an official API: Google allows it for personal, non-commercial feed readers.
/// </summary>
internal sealed class GoogleNewsSource(FeedFetcher fetcher, IOptions<NewsReaderOptions> options) : INewsSource
{
    public Task<SourceBatch> FetchAsync(IReadOnlyList<Coin> coins, CancellationToken ct)
    {
        var o = options.Value;
        if (!o.GoogleNews.Enabled) return Task.FromResult(new SourceBatch([], []));

        var jobs = coins.Select(coin => (
            Id: $"google:{coin.Symbol}",
            Fetch: (Func<CancellationToken, Task<IReadOnlyList<SourcedItem>>>)(async token =>
            {
                var items = await fetcher.FetchAsync(SearchUrl(coin, o.GoogleNews), token).ConfigureAwait(false);
                return items.Select(i =>
                {
                    var source = i.SourceName ?? "Google News";
                    return new SourcedItem(
                        $"google:{coin.Symbol}", StripSourceSuffix(i.Title, source), i.Url, source,
                        i.PublishedAt, Summary: null, i.Categories,
                        ForCoin: o.GoogleNews.RequireCoinInHeadline ? null : coin.Symbol);
                }).ToList();
            })));
        return FeedFetcher.RunAllAsync(jobs, o.GoogleNews.MaxParallelRequests, ct);
    }

    internal static string SearchUrl(Coin coin, GoogleNewsOptions o)
    {
        var query = Uri.EscapeDataString($"{coin.GoogleNewsQuery} when:{o.Days}d");
        var lang = o.Language.Split('-')[0];
        return $"https://news.google.com/rss/search?q={query}&hl={o.Language}&gl={o.Country}&ceid={o.Country}:{lang}";
    }

    /// <summary>Google titles end in " - Publisher"; drop that, the publisher is stored separately.</summary>
    internal static string StripSourceSuffix(string title, string source)
    {
        var suffix = " - " + source;
        return title.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ? title[..^suffix.Length].TrimEnd() : title;
    }
}
