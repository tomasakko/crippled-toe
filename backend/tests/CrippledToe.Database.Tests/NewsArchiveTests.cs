using CrippledToe.News;
using CrippledToe.News.Archive;
using CrippledToe.News.Takes;
using Microsoft.Extensions.Time.Testing;

namespace CrippledToe.Database.Tests;

[Collection(PostgresTests.Name)]
public sealed class NewsArchiveTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);
    private static readonly Coin Bitcoin = KnownCoins.Find("BTC");

    private static NewsArticle Article(string slug, int hoursAgo, string? summary = "Short summary.") => new()
    {
        Title = $"Bitcoin {slug}",
        Url = new Uri($"https://example.com/{slug}"),
        Source = "Decrypt",
        PublishedAt = Now.AddHours(-hoursAgo),
        Summary = summary,
        Coins = ["BTC"],
        FoundVia = ["rss:Decrypt", "google:BTC"],
    };

    private async Task<(Core.Storage.Database Database, PostgresNewsArchive Archive)> ArchiveAsync()
    {
        var database = await postgres.NewDatabaseAsync(schemas: new PostgresNewsArchive.Schema());
        return (database, new PostgresNewsArchive(database, new FakeTimeProvider(Now)));
    }

    [Fact]
    public async Task Latest_news_comes_back_in_order_with_its_take_numbered_for_its_articles()
    {
        var (database, archive) = await ArchiveAsync();
        await using var _ = database;
        IReadOnlyList<NewsArticle> before = [Article("rallies", 3), Article("dips", 5, summary: null)];
        var take = new CoinTake("Up, then down.", Sentiment.Mixed, [new Disagreement("Up vs down", [1, 2])], "fake", Now,
            Links: [new SummaryLink("down", 2)]);
        var stored = new StoredTake(take, [.. before.Select(a => a.Url)]);
        await archive.SaveAsync(new CoinNews("BTC", "Bitcoin", Now, before, new TakeResult(TakeState.Ready, take)), stored, newTake: true);

        IReadOnlyList<NewsArticle> after = [Article("miners sell", 1), .. before];
        await archive.SaveAsync(new CoinNews("BTC", "Bitcoin", Now.AddMinutes(30), after,
            new TakeResult(TakeState.Ready, stored.RenumberedFor(after))), stored, newTake: false);

        var saved = await archive.LatestAsync(Bitcoin);

        Assert.NotNull(saved);
        Assert.Equal(Now.AddMinutes(30), saved.News.FetchedAt);
        Assert.Equal(after, saved.News.Articles, ArticleComparer.Instance);
        Assert.Null(saved.News.Articles[2].Summary);
        Assert.Equal([2, 3], Assert.Single(saved.News.Take.Take!.Disagreements).ArticleNumbers);
        Assert.Equal(3, Assert.Single(saved.News.Take.Take.Links).ArticleNumber);
        Assert.Equal(stored.MadeFrom, saved.Take!.MadeFrom);
        Assert.Equal(1, await CountAsync(database, "coin_takes"));
        Assert.Equal(3, await CountAsync(database, "news_articles"));
    }

    [Fact]
    public async Task A_coin_without_saved_news_has_none()
    {
        var (database, archive) = await ArchiveAsync();
        await using var _ = database;

        Assert.Null(await archive.LatestAsync(Bitcoin));
    }

    [Fact]
    public async Task News_without_a_take_keeps_its_state_and_error()
    {
        var (database, archive) = await ArchiveAsync();
        await using var _ = database;
        await archive.SaveAsync(new CoinNews("BTC", "Bitcoin", Now, [Article("rallies", 1)],
            new TakeResult(TakeState.Error, Error: "Claude could not be reached.")), take: null, newTake: false);

        var saved = await archive.LatestAsync(Bitcoin);

        Assert.Equal(TakeState.Error, saved!.News.Take.State);
        Assert.Equal("Claude could not be reached.", saved.News.Take.Error);
        Assert.Null(saved.Take);
    }

    [Fact]
    public async Task An_article_about_two_coins_keeps_both()
    {
        var (database, archive) = await ArchiveAsync();
        await using var _ = database;
        var article = Article("and ether rally", 1);
        var asEther = article with { Coins = ["ETH", "BTC"], FoundVia = ["rss:Decrypt", "google:ETH"] };

        await archive.SaveAsync(new CoinNews("BTC", "Bitcoin", Now, [article], new TakeResult(TakeState.NotConfigured)), take: null, newTake: false);
        await archive.SaveAsync(new CoinNews("ETH", "Ethereum", Now, [asEther], new TakeResult(TakeState.NotConfigured)), take: null, newTake: false);

        var saved = Assert.Single((await archive.LatestAsync(Bitcoin))!.News.Articles);
        Assert.Equal(["BTC", "ETH"], saved.Coins);
        Assert.Equal(["rss:Decrypt", "google:BTC", "google:ETH"], saved.FoundVia);
    }

    [Fact]
    public async Task Articles_older_than_a_year_are_dropped()
    {
        var (database, archive) = await ArchiveAsync();
        await using var _ = database;

        await archive.SaveAsync(new CoinNews("BTC", "Bitcoin", Now, [Article("old", 24 * 400), Article("new", 1)],
            new TakeResult(TakeState.NotConfigured)), take: null, newTake: false);

        Assert.Equal(1, await CountAsync(database, "news_articles"));
    }

    private static async Task<long> CountAsync(Core.Storage.Database database, string table)
    {
        await using var command = database.DataSource!.CreateCommand($"SELECT count(*) FROM {table}");
        return (long)(await command.ExecuteScalarAsync())!;
    }

    /// <summary>Records compare their lists by reference, so compare articles field by field.</summary>
    private sealed class ArticleComparer : IEqualityComparer<NewsArticle>
    {
        public static readonly ArticleComparer Instance = new();

        public bool Equals(NewsArticle? x, NewsArticle? y) =>
            x is not null && y is not null && x.Url == y.Url && x.Title == y.Title && x.Source == y.Source
            && x.PublishedAt == y.PublishedAt && x.Summary == y.Summary && x.Coins.SequenceEqual(y.Coins) && x.FoundVia.SequenceEqual(y.FoundVia);

        public int GetHashCode(NewsArticle obj) => obj.Url.GetHashCode();
    }
}
