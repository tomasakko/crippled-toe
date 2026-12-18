using CrippledToe.News.Processing;
using CrippledToe.News.Sources;
using Microsoft.Extensions.Options;

namespace CrippledToe.News;

/// <summary>Collects recent news per coin from every registered source.</summary>
public interface INewsReader
{
    Task<NewsReadResult> ReadAsync(IReadOnlyList<Coin> coins, CancellationToken ct = default);
}

/// <summary>
/// Fetches all sources at once, then: drops non-news and old items, tags coins, merges duplicates,
/// and keeps the newest <see cref="NewsReaderOptions.MaxArticlesPerCoin"/> per coin.
/// A feed that fails is reported in <see cref="NewsReadResult.Sources"/> and does not stop the rest.
/// </summary>
internal sealed class NewsReader(
    IEnumerable<INewsSource> sources,
    IOptions<NewsReaderOptions> options,
    TimeProvider clock) : INewsReader
{
    public async Task<NewsReadResult> ReadAsync(IReadOnlyList<Coin> coins, CancellationToken ct = default)
    {
        var o = options.Value;
        var now = clock.GetUtcNow();
        var batches = await Task.WhenAll(sources.Select(s => s.FetchAsync(coins, ct))).ConfigureAwait(false);

        var tagger = new CoinTagger(coins);
        var filter = new TitleFilter(o.BlockedTitlePatterns);
        var oldest = now - o.MaxAge;

        var articles = new List<NewsArticle>();
        foreach (var item in batches.SelectMany(b => b.Items))
        {
            if (filter.IsBlocked(item.Title)) continue;
            // No date: treat as fresh rather than lose it. Future dates (bad clocks) are capped at now.
            var published = item.PublishedAt is { } p ? (p > now ? now : p) : now;
            if (published < oldest) continue;

            // Coins named in the headline, summary or categories; a per-coin search always counts for its coin.
            var tagged = tagger.Tag([item.Title, item.Summary, .. item.Categories]);
            var coinsFor = item.ForCoin is { } c && !tagged.Contains(c) ? [c, .. tagged] : tagged;
            if (coinsFor.Count == 0) continue;

            articles.Add(new NewsArticle
            {
                Title = item.Title,
                Url = item.Url,
                Source = item.Source,
                PublishedAt = published,
                Summary = item.Summary,
                Coins = coinsFor,
                FoundVia = [item.FoundVia],
            });
        }

        var merged = Deduplicator.Merge(articles, o.DuplicateTitleSimilarity);
        var byCoin = coins.ToDictionary(
            coin => coin.Symbol,
            coin => (IReadOnlyList<NewsArticle>)merged
                .Where(a => a.Coins.Contains(coin.Symbol))
                .OrderByDescending(a => a.PublishedAt)
                .Take(o.MaxArticlesPerCoin)
                .ToList());

        return new NewsReadResult(now, byCoin, batches.SelectMany(b => b.Statuses).ToList());
    }
}
