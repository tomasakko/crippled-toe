namespace CrippledToe.News.Takes;

public enum Sentiment
{
    Positive,
    Mixed,
    Negative,
}

/// <summary>Where two sources tell a different story about the same coin.</summary>
public sealed record Disagreement(string Point, IReadOnlyList<int> ArticleNumbers);

/// <summary>One good or bad point in the news, with the articles it comes from.</summary>
public sealed record NewsPoint(string Point, IReadOnlyList<int> ArticleNumbers);

/// <summary>Words of the summary that come from one article, so the app can link them to it.</summary>
/// <param name="Quote">Copied exactly from the summary.</param>
public sealed record SummaryLink(string Quote, int ArticleNumber);

/// <summary>The LLM's short read of a coin's recent news. Article numbers are 1-based positions in the article list.</summary>
public sealed record CoinTake(
    string Summary,
    Sentiment Sentiment,
    IReadOnlyList<Disagreement> Disagreements,
    string Model,
    DateTimeOffset MadeAt,
    IReadOnlyList<SummaryLink>? Links = null,
    IReadOnlyList<NewsPoint>? Upsides = null,
    IReadOnlyList<NewsPoint>? Downsides = null)
{
    public IReadOnlyList<SummaryLink> Links { get; init; } = Links ?? [];

    public IReadOnlyList<NewsPoint> Upsides { get; init; } = Upsides ?? [];

    public IReadOnlyList<NewsPoint> Downsides { get; init; } = Downsides ?? [];
}

/// <summary>Turns a coin's articles into a <see cref="CoinTake"/>.</summary>
public interface ICoinSummarizer
{
    /// <summary>False when the summarizer can't run, e.g. no API key is set.</summary>
    bool IsConfigured { get; }

    /// <exception cref="SummarizerException">The model could not give a usable take.</exception>
    Task<CoinTake> SummarizeAsync(Coin coin, IReadOnlyList<NewsArticle> articles, CancellationToken ct = default);
}

public sealed class SummarizerException(string message, Exception? inner = null) : Exception(message, inner);
