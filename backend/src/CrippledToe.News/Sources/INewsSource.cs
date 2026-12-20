namespace CrippledToe.News.Sources;

/// <summary>
/// Somewhere news comes from: publisher and forum feeds, Google News and Hacker News searches, YouTube channel feeds.
/// Add a source by implementing this and registering it; the reader merges all of them.
/// </summary>
public interface INewsSource
{
    Task<SourceBatch> FetchAsync(IReadOnlyList<Coin> coins, CancellationToken ct);
}

/// <summary>What one source returned, with a status per feed or search it hit.</summary>
public sealed record SourceBatch(IReadOnlyList<SourcedItem> Items, IReadOnlyList<SourceStatus> Statuses);

/// <summary>An article as a source found it, before filtering, tagging and dedupe.</summary>
/// <param name="FoundVia">Feed or search id, e.g. "rss:Decrypt" or "google:BTC".</param>
/// <param name="ForCoin">Set when the source searched for one coin, so the article counts for it.</param>
public sealed record SourcedItem(
    string FoundVia,
    string Title,
    Uri Url,
    string Source,
    DateTimeOffset? PublishedAt,
    string? Summary,
    IReadOnlyList<string> Categories,
    string? ForCoin = null);
