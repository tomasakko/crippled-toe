using System.Text.RegularExpressions;

namespace CrippledToe.News.Takes;

/// <summary>
/// A fake take built from the headlines with a word list, so the app can be tried without an API key
/// (Takes:Source=Demo). Its summary says it is a demo.
/// </summary>
internal sealed partial class DemoCoinSummarizer(TimeProvider clock) : ICoinSummarizer
{
    public const string ModelName = "demo";

    public bool IsConfigured => true;

    public Task<CoinTake> SummarizeAsync(Coin coin, IReadOnlyList<NewsArticle> articles, CancellationToken ct = default)
    {
        var upbeat = IndexesMatching(articles, Upbeat());
        var gloomy = IndexesMatching(articles, Gloomy());
        var sentiment = upbeat.Count == gloomy.Count ? Sentiment.Mixed
            : upbeat.Count > gloomy.Count ? Sentiment.Positive : Sentiment.Negative;

        var newest = articles[0];
        var summary = $"Demo take, not written by an AI: {articles.Count} recent articles mention {coin.Name}. " +
            $"The newest is \"{newest.Title}\" from {newest.Source}. " +
            $"{upbeat.Count} headlines sound upbeat and {gloomy.Count} sound gloomy.";

        // A headline can match both lists ("gains" and "lows"); only clearly opposite ones disagree.
        var onlyUpbeat = upbeat.Except(gloomy).FirstOrDefault();
        var onlyGloomy = gloomy.Except(upbeat).FirstOrDefault();
        IReadOnlyList<Disagreement> disagreements = onlyUpbeat > 0 && onlyGloomy > 0
            ? [new Disagreement($"Article {onlyUpbeat} sounds upbeat about {coin.Name}, article {onlyGloomy} sounds gloomy.", [onlyUpbeat, onlyGloomy])]
            : [];

        IReadOnlyList<SummaryLink> links = [new($"\"{newest.Title}\"", 1)];
        return Task.FromResult(new CoinTake(
            summary, sentiment, disagreements, ModelName, clock.GetUtcNow(), links,
            HeadlinePoints(articles, OnlyIn(upbeat, gloomy)), HeadlinePoints(articles, OnlyIn(gloomy, upbeat))));
    }

    private const int MaxPoints = 3;

    private static IEnumerable<int> OnlyIn(List<int> these, List<int> others) => these.Except(others);

    private static List<NewsPoint> HeadlinePoints(IReadOnlyList<NewsArticle> articles, IEnumerable<int> numbers) =>
        [.. numbers.Take(MaxPoints).Select(n => new NewsPoint(articles[n - 1].Title, [n]))];

    private static List<int> IndexesMatching(IReadOnlyList<NewsArticle> articles, Regex words) =>
        [.. articles.Select((a, i) => (a, number: i + 1)).Where(x => words.IsMatch(x.a.Title)).Select(x => x.number)];

    [GeneratedRegex(@"\b(surge|soar|rall(y|ies)|jump|gain|record|high|bull|rise|climb|approv)", RegexOptions.IgnoreCase)]
    private static partial Regex Upbeat();

    [GeneratedRegex(@"\b(drop|fall|plunge|crash|slump|loss|low|bear|sell-?off|rout|hack|ban|lawsuit)", RegexOptions.IgnoreCase)]
    private static partial Regex Gloomy();
}
