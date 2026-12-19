namespace CrippledToe.News.Takes;

public enum Sentiment
{
    Positive,
    Mixed,
    Negative,
}

/// <summary>Where two sources tell a different story about the same coin.</summary>
public sealed record Disagreement(string Point, IReadOnlyList<int> ArticleNumbers);

/// <summary>The LLM's short read of a coin's recent news.</summary>
/// <param name="ArticleNumbers">1-based positions in the article list the take was made from.</param>
public sealed record CoinTake(
    string Summary,
    Sentiment Sentiment,
    IReadOnlyList<Disagreement> Disagreements,
    string Model,
    DateTimeOffset MadeAt);

/// <summary>Turns a coin's articles into a <see cref="CoinTake"/>.</summary>
public interface ICoinSummarizer
{
    /// <summary>False when the summarizer can't run, e.g. no API key is set.</summary>
    bool IsConfigured { get; }

    /// <exception cref="SummarizerException">The model could not give a usable take.</exception>
    Task<CoinTake> SummarizeAsync(Coin coin, IReadOnlyList<NewsArticle> articles, CancellationToken ct = default);
}

public sealed class SummarizerException(string message, Exception? inner = null) : Exception(message, inner);
