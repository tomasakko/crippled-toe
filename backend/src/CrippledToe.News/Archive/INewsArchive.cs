using CrippledToe.News.Takes;

namespace CrippledToe.News.Archive;

/// <summary>A take and the articles it was made from, in the order its article numbers count.</summary>
public sealed record StoredTake(CoinTake Take, IReadOnlyList<Uri> MadeFrom)
{
    /// <summary>True when <paramref name="articles"/> are exactly the ones the take was made from.</summary>
    public bool IsFor(IReadOnlyList<NewsArticle> articles) => MadeFrom.SequenceEqual(articles.Select(a => a.Url));

    /// <summary>
    /// The take with its article numbers moved to where the same articles sit in <paramref name="articles"/>.
    /// Numbers of articles no longer listed are dropped, and so are summary links to them.
    /// </summary>
    public CoinTake RenumberedFor(IReadOnlyList<NewsArticle> articles)
    {
        var position = new Dictionary<Uri, int>();
        for (var i = 0; i < articles.Count; i++) position.TryAdd(articles[i].Url, i + 1);

        int? Moved(int number) =>
            number >= 1 && number <= MadeFrom.Count && position.TryGetValue(MadeFrom[number - 1], out var now) ? now : null;
        IReadOnlyList<int> MovedAll(IReadOnlyList<int> numbers) => [.. numbers.Select(Moved).OfType<int>()];

        return Take with
        {
            Disagreements = [.. Take.Disagreements.Select(d => d with { ArticleNumbers = MovedAll(d.ArticleNumbers) })],
            Upsides = [.. Take.Upsides.Select(p => p with { ArticleNumbers = MovedAll(p.ArticleNumbers) })],
            Downsides = [.. Take.Downsides.Select(p => p with { ArticleNumbers = MovedAll(p.ArticleNumbers) })],
            Links = [.. Take.Links.Select(l => Moved(l.ArticleNumber) is { } now ? l with { ArticleNumber = now } : null).OfType<SummaryLink>()],
        };
    }
}

/// <summary>A coin's latest news as it was saved, with the take behind it.</summary>
public sealed record SavedNews(CoinNews News, StoredTake? Take);

/// <summary>Keeps every coin's latest news, all articles seen and every take, so a restart starts from them.</summary>
public interface INewsArchive
{
    /// <param name="newTake">True when <paramref name="take"/> was just made, so it joins the take history.</param>
    Task SaveAsync(CoinNews news, StoredTake? take, bool newTake, CancellationToken ct = default);

    /// <summary>The coin's latest saved news, or null when there is none.</summary>
    Task<SavedNews?> LatestAsync(Coin coin, CancellationToken ct = default);
}

/// <summary>Without a database news lives only in memory, as before.</summary>
internal sealed class NoNewsArchive : INewsArchive
{
    public Task SaveAsync(CoinNews news, StoredTake? take, bool newTake, CancellationToken ct = default) => Task.CompletedTask;

    public Task<SavedNews?> LatestAsync(Coin coin, CancellationToken ct = default) => Task.FromResult<SavedNews?>(null);
}
