using CrippledToe.News.Parsing;
using Microsoft.Extensions.Options;

namespace CrippledToe.News.Sources;

/// <summary>One Hacker News search per coin; the coin tagger keeps only stories whose headline names the coin.</summary>
internal sealed class HackerNewsSource(FeedFetcher fetcher, IOptions<NewsReaderOptions> options) : INewsSource
{
    internal const string SourceName = "Hacker News";

    public Task<SourceBatch> FetchAsync(IReadOnlyList<Coin> coins, CancellationToken ct)
    {
        var o = options.Value;
        if (!o.HackerNews.Enabled) return Task.FromResult(new SourceBatch([], []));

        var jobs = coins.Select(coin => (
            Id: $"hackernews:{coin.Symbol}",
            Fetch: (Func<CancellationToken, Task<IReadOnlyList<SourcedItem>>>)(async token =>
            {
                var url = HackerNewsOptions.SearchUrl(coin, o.HackerNews);
                var items = await fetcher.FetchAsync(url, HackerNewsParser.ParseAsync, token).ConfigureAwait(false);
                return items.Select(i => new SourcedItem(
                    $"hackernews:{coin.Symbol}", i.Title, i.Url, SourceName, i.PublishedAt, i.Summary, i.Categories)).ToList();
            })));
        return FeedFetcher.RunAllAsync(jobs, o.MaxParallelRequests, ct);
    }
}
