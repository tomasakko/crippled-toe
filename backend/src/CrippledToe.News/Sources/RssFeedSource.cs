using Microsoft.Extensions.Options;

namespace CrippledToe.News.Sources;

/// <summary>
/// Publisher RSS/Atom feeds from <see cref="NewsReaderOptions.Feeds"/> and YouTube channel feeds from
/// <see cref="NewsReaderOptions.YouTube"/>. Coins are tagged later.
/// </summary>
internal sealed class RssFeedSource(FeedFetcher fetcher, IOptions<NewsReaderOptions> options) : INewsSource
{
    public Task<SourceBatch> FetchAsync(IReadOnlyList<Coin> coins, CancellationToken ct)
    {
        var o = options.Value;
        var publishers = o.Feeds.Where(f => f.Enabled)
            .Select(feed => new Feed($"rss:{feed.Name}", feed.Url, feed.Name));
        var channels = o.YouTube.Enabled
            ? o.YouTube.Channels.Where(c => c.Enabled).Select(channel => new Feed(
                $"youtube:{channel.Name}", YouTubeOptions.FeedUrl(channel.ChannelId), $"YouTube · {channel.Name}"))
            : [];

        var jobs = publishers.Concat(channels).Select(feed => (
            feed.Id,
            Fetch: (Func<CancellationToken, Task<IReadOnlyList<SourcedItem>>>)(async token =>
            {
                var items = await fetcher.FetchAsync(feed.Url, token).ConfigureAwait(false);
                return items.Select(i => new SourcedItem(
                    feed.Id, i.Title, i.Url, feed.SourceName, i.PublishedAt, i.Summary, i.Categories)).ToList();
            })));
        return FeedFetcher.RunAllAsync(jobs, o.MaxParallelRequests, ct);
    }

    private sealed record Feed(string Id, string Url, string SourceName);
}
