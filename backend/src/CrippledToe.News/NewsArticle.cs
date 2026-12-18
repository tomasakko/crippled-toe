namespace CrippledToe.News;

/// <summary>One merged, deduplicated article, tagged with the coins it is about.</summary>
public sealed record NewsArticle
{
    public required string Title { get; init; }

    /// <summary>Link to the article. For Google News results this is a news.google.com redirect.</summary>
    public required Uri Url { get; init; }

    /// <summary>Publisher name, e.g. "Decrypt" or "Bloomberg.com".</summary>
    public required string Source { get; init; }

    public required DateTimeOffset PublishedAt { get; init; }

    /// <summary>Short plain-text summary from the feed. Google News gives none.</summary>
    public string? Summary { get; init; }

    /// <summary>Tickers of the coins this article is about.</summary>
    public required IReadOnlyList<string> Coins { get; init; }

    /// <summary>Which feeds returned this article, e.g. "rss:Decrypt", "google:BTC".</summary>
    public required IReadOnlyList<string> FoundVia { get; init; }
}

/// <summary>How one feed or search did in a read.</summary>
public sealed record SourceStatus(string Id, bool Ok, int ItemCount, string? Error = null);

/// <summary>The outcome of one read across all sources.</summary>
public sealed record NewsReadResult(
    DateTimeOffset FetchedAt,
    IReadOnlyDictionary<string, IReadOnlyList<NewsArticle>> ByCoin,
    IReadOnlyList<SourceStatus> Sources);
