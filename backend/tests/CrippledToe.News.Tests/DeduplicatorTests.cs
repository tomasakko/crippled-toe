using CrippledToe.News.Processing;

namespace CrippledToe.News.Tests;

public class DeduplicatorTests
{
    private static NewsArticle Article(string title, string url, string? summary = null, string coin = "BTC", string via = "rss:A") => new()
    {
        Title = title,
        Url = new Uri(url),
        Source = "Src",
        PublishedAt = new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero),
        Summary = summary,
        Coins = [coin],
        FoundVia = [via],
    };

    [Fact]
    public void Same_url_without_tracking_params_is_one_article()
    {
        var merged = Deduplicator.Merge(
            [Article("One", "https://www.a.example/x/?utm_source=rss"), Article("Two", "https://a.example/x")], 0.8);
        Assert.Single(merged);
    }

    [Fact]
    public void Same_headline_merges_and_keeps_the_copy_with_a_summary()
    {
        var merged = Deduplicator.Merge(
        [
            Article("Bitcoin's rally stalls near $45K", "https://news.google.com/rss/articles/AAA", coin: "BTC", via: "google:BTC"),
            Article("Bitcoin’s rally stalls near $45K", "https://example.com/rally", "Profits taken.", coin: "ETH", via: "rss:Example"),
        ], 0.8);

        var article = Assert.Single(merged);
        Assert.Equal("Profits taken.", article.Summary);
        Assert.Equal(["ETH", "BTC"], article.Coins);
        Assert.Equal(["rss:Example", "google:BTC"], article.FoundVia);
    }

    [Fact]
    public void Cut_off_headline_matches_the_full_one()
    {
        var merged = Deduplicator.Merge(
        [
            Article("Bitcoin, Ethereum, XRP, Dogecoin Climb Even as 'Extreme Fear' Lingers: Analyst Says Optimism 'Surging' Around This Major Coin", "https://a.example/1"),
            Article("Bitcoin, Ethereum, XRP, Dogecoin Climb Even as 'Extreme Fear' Lingers: Analyst Says Optimism 'Surging' Ar", "https://b.example/2"),
        ], 0.8);
        Assert.Single(merged);
    }

    [Fact]
    public void Different_stories_stay_apart()
    {
        var merged = Deduplicator.Merge(
            [Article("Bitcoin price hits $100K", "https://a.example/1"), Article("Bitcoin price hits $90K", "https://b.example/2")], 0.8);
        Assert.Equal(2, merged.Count);
    }
}
