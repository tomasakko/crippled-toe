using Microsoft.Extensions.Options;

namespace CrippledToe.News.Sources;

/// <summary>Publisher RSS/Atom feeds from <see cref="NewsReaderOptions.Feeds"/>. Coins are tagged later.</summary>
internal sealed class RssFeedSource(FeedFetcher fetcher, IOptions<NewsReaderOptions> options) : INewsSource
{
    public Task<SourceBatch> FetchAsync(IReadOnlyList<Coin> coins, CancellationToken ct)
    {
        var o = options.Value;
        var jobs = o.Feeds.Where(f => f.Enabled).Select(feed => (
            Id: $"rss:{feed.Name}",
            Fetch: (Func<CancellationToken, Task<IReadOnlyList<SourcedItem>>>)(async token =>
            {
                var items = await fetcher.FetchAsync(feed.Url, token).ConfigureAwait(false);
                return items.Select(i => new SourcedItem(
                    $"rss:{feed.Name}", i.Title, i.Url, feed.Name, i.PublishedAt, i.Summary, i.Categories)).ToList();
            })));
        return FeedFetcher.RunAllAsync(jobs, o.MaxParallelRequests, ct);
    }
}
