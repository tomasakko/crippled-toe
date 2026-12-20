using CrippledToe.News.Parsing;
using Microsoft.Extensions.Options;

namespace CrippledToe.News.Sources;

/// <summary>
/// Publisher RSS/Atom feeds from <see cref="NewsReaderOptions.Feeds"/> and YouTube channel feeds from
/// <see cref="NewsReaderOptions.YouTube"/>. Coins are tagged later, unless the feed is about one coin.
/// </summary>
internal sealed class RssFeedSource(FeedFetcher fetcher, IOptions<NewsReaderOptions> options) : INewsSource
{
    public Task<SourceBatch> FetchAsync(IReadOnlyList<Coin> coins, CancellationToken ct)
    {
        var o = options.Value;
        var publishers = o.Feeds.Where(f => f.Enabled)
            .Select(feed => new Feed($"rss:{feed.Name}", feed.Url, feed.Name, feed.Coin?.Trim().ToUpperInvariant(), feed.MaxItems));
        var channels = o.YouTube.Enabled
            ? o.YouTube.Channels.Where(c => c.Enabled).Select(channel => new Feed(
                $"youtube:{channel.Name}", YouTubeOptions.FeedUrl(channel.ChannelId), $"YouTube · {channel.Name}"))
            : [];

        var jobs = publishers.Concat(channels).Select(feed => (
            feed.Id,
            Fetch: (Func<CancellationToken, Task<IReadOnlyList<SourcedItem>>>)(async token =>
            {
                var items = await fetcher.FetchAsync(feed.Url, token).ConfigureAwait(false);
                return Newest(items, feed.MaxItems).Select(i => new SourcedItem(
                    feed.Id, i.Title, i.Url, feed.SourceName, i.PublishedAt, i.Summary, i.Categories, feed.Coin)).ToList();
            })));
        return FeedFetcher.RunAllAsync(jobs, o.MaxParallelRequests, ct);
    }

    // Undated items count as fresh, as in the reader.
    private static IEnumerable<FeedItem> Newest(IReadOnlyList<FeedItem> items, int? maxItems) => maxItems is { } max
        ? items.OrderByDescending(i => i.PublishedAt ?? DateTimeOffset.MaxValue).Take(max)
        : items;

    private sealed record Feed(string Id, string Url, string SourceName, string? Coin = null, int? MaxItems = null);
}
