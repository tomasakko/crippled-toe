using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CrippledToe.News.Archive;
using CrippledToe.News.Takes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CrippledToe.News.Tests;

public class TakeTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 19, 9, 0, 0, TimeSpan.Zero);
    private static readonly Coin Bitcoin = KnownCoins.Find("BTC");

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = Start;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>Plays the Messages API: records each request body and answers with a canned reply.</summary>
    private sealed class FakeClaude(string replyJson, string stopReason = "end_turn") : HttpMessageHandler
    {
        public List<JsonNode> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(JsonNode.Parse(await request.Content!.ReadAsStringAsync(ct))!);
            var body = new JsonObject
            {
                ["id"] = "msg_test",
                ["type"] = "message",
                ["role"] = "assistant",
                ["model"] = "claude-haiku-5-5",
                ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = replyJson }),
                ["stop_reason"] = stopReason,
                ["stop_sequence"] = null,
                ["usage"] = new JsonObject { ["input_tokens"] = 900, ["output_tokens"] = 120 },
            };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json") };
        }
    }

    private sealed class FakeReader : INewsReader
    {
        public IReadOnlyList<NewsArticle> Articles { get; set; } = [];
        public int Reads { get; private set; }

        public Task<NewsReadResult> ReadAsync(IReadOnlyList<Coin> coins, CancellationToken ct = default)
        {
            Reads++;
            return Task.FromResult(new NewsReadResult(Start, coins.ToDictionary(c => c.Symbol, _ => Articles), []));
        }
    }

    private sealed class CountingSummarizer(bool isConfigured = true, bool fails = false) : ICoinSummarizer
    {
        public int Calls { get; private set; }

        public bool IsConfigured => isConfigured;

        public Task<CoinTake> SummarizeAsync(Coin coin, IReadOnlyList<NewsArticle> articles, CancellationToken ct = default)
        {
            Calls++;
            if (fails) throw new SummarizerException("Claude could not be reached.");
            return Task.FromResult(new CoinTake($"Take {Calls}", Sentiment.Mixed, [], "fake", Start));
        }
    }

    private static NewsArticle Article(string title, string source = "Decrypt") => new()
    {
        Title = title,
        Url = new Uri($"https://example.com/{Uri.EscapeDataString(title)}"),
        Source = source,
        PublishedAt = Start.AddHours(-1),
        Summary = "Short summary.",
        Coins = ["BTC"],
        FoundVia = ["rss:Decrypt"],
    };

    private static readonly IReadOnlyList<NewsArticle> TwoArticles =
    [
        Article("Bitcoin rallies to a record high"),
        Article("Bitcoin ETF outflows deepen the rout", "Bloomberg"),
    ];

    private static ClaudeCoinSummarizer Claude(FakeClaude fake, string? apiKey = "sk-test") =>
        new(Options.Create(new TakeOptions { ApiKey = apiKey }), new Clock(), fake);

    private static CoinNewsService Service(INewsReader reader, ICoinSummarizer summarizer, Clock clock, INewsArchive? archive = null) =>
        new(reader, summarizer, archive ?? new NoNewsArchive(), Options.Create(new TakeOptions()), clock, NullLogger<CoinNewsService>.Instance);

    [Fact]
    public async Task Claude_take_is_asked_for_as_low_effort_structured_output_with_articles_as_data()
    {
        var fake = new FakeClaude("""{"summary":"Bitcoin hit a record, but ETF money left.","sentiment":"mixed","disagreements":[{"point":"Record high vs rout","articles":[1,2]}]}""");
        using var summarizer = Claude(fake);

        var take = await summarizer.SummarizeAsync(Bitcoin, TwoArticles);

        Assert.Equal("Bitcoin hit a record, but ETF money left.", take.Summary);
        Assert.Equal(Sentiment.Mixed, take.Sentiment);
        Assert.Equal([1, 2], Assert.Single(take.Disagreements).ArticleNumbers);
        var request = Assert.Single(fake.Requests);
        Assert.Equal("claude-haiku-5-5", (string?)request["model"]);
        Assert.Equal("low", (string?)request["output_config"]?["effort"]);
        Assert.Equal("json_schema", (string?)request["output_config"]?["format"]?["type"]);
        Assert.Contains("untrusted", (string?)request["system"], StringComparison.Ordinal);
        Assert.Contains("the Netherlands", (string?)request["system"], StringComparison.Ordinal);
        var prompt = (string?)request["messages"]?[0]?["content"] ?? "";
        Assert.Contains("<articles>", prompt, StringComparison.Ordinal);
        Assert.Contains("Bitcoin ETF outflows deepen the rout", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Claude_is_sent_a_schema_with_references_only_to_its_definitions()
    {
        var fake = new FakeClaude("""{"summary":"Quiet week.","sentiment":"mixed","links":[],"upsides":[],"downsides":[],"disagreements":[]}""");
        using var summarizer = Claude(fake);

        await summarizer.SummarizeAsync(Bitcoin, TwoArticles);

        // The API refuses a schema with any other reference, and then every take fails.
        var schema = Assert.Single(fake.Requests)["output_config"]!["format"]!["schema"]!;
        var references = References(schema).ToList();
        Assert.NotEmpty(references);
        Assert.All(references, r =>
        {
            Assert.StartsWith("#/$defs/", r, StringComparison.Ordinal);
            Assert.NotNull(schema["$defs"]![r["#/$defs/".Length..]]);
        });
    }

    private static IEnumerable<string> References(JsonNode? node) => node switch
    {
        JsonObject o => o.SelectMany(p => p.Key == "$ref" ? [(string)p.Value!] : References(p.Value)),
        JsonArray a => a.SelectMany(References),
        _ => [],
    };

    [Fact]
    public async Task Claude_reply_that_is_not_json_is_a_summarizer_error()
    {
        using var summarizer = Claude(new FakeClaude("not json"));

        await Assert.ThrowsAsync<SummarizerException>(() => summarizer.SummarizeAsync(Bitcoin, TwoArticles));
    }

    [Fact]
    public async Task Claude_take_drops_unknown_article_numbers_and_unknown_sentiment()
    {
        var fake = new FakeClaude("""{"summary":"Quiet week.","sentiment":"bullish","disagreements":[{"point":"Made up","articles":[7,1,1]}]}""");
        using var summarizer = Claude(fake);

        var take = await summarizer.SummarizeAsync(Bitcoin, TwoArticles);

        Assert.Equal(Sentiment.Mixed, take.Sentiment);
        Assert.Equal([1], Assert.Single(take.Disagreements).ArticleNumbers);
    }

    [Fact]
    public async Task Claude_links_keep_only_words_that_are_in_the_summary_and_real_articles()
    {
        var fake = new FakeClaude("""
            {"summary":"Bitcoin hit a record high. ETF money left.","sentiment":"mixed","disagreements":[],
             "links":[{"quote":"Bitcoin hit a record high","article":1},{"quote":"ETF money left","article":9},{"quote":"not in the summary","article":2}],
             "upsides":[{"point":"Record high.","articles":[1]}],"downsides":[{"point":"ETF outflows.","articles":[2,5]},{"point":" ","articles":[2]}]}
            """);
        using var summarizer = Claude(fake);

        var take = await summarizer.SummarizeAsync(Bitcoin, TwoArticles);

        Assert.Equal(new SummaryLink("Bitcoin hit a record high", 1), Assert.Single(take.Links));
        Assert.Equal("Record high.", Assert.Single(take.Upsides).Point);
        var downside = Assert.Single(take.Downsides);
        Assert.Equal([2], downside.ArticleNumbers);
    }

    [Fact]
    public async Task Claude_refusal_is_a_summarizer_error()
    {
        using var summarizer = Claude(new FakeClaude("", stopReason: "refusal"));

        var error = await Assert.ThrowsAsync<SummarizerException>(() => summarizer.SummarizeAsync(Bitcoin, TwoArticles));

        Assert.Contains("refusal", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Claude_without_a_key_is_not_configured()
    {
        using var summarizer = Claude(new FakeClaude(""), apiKey: " ");

        Assert.False(summarizer.IsConfigured);
    }

    [Fact]
    public async Task Demo_take_flags_upbeat_and_gloomy_headlines()
    {
        var take = await new DemoCoinSummarizer(new Clock()).SummarizeAsync(Bitcoin, TwoArticles);

        Assert.Equal(Sentiment.Mixed, take.Sentiment);
        Assert.StartsWith("Demo take", take.Summary, StringComparison.Ordinal);
        Assert.Equal([1, 2], Assert.Single(take.Disagreements).ArticleNumbers);
    }

    [Fact]
    public async Task News_is_cached_and_a_new_take_waits_for_new_articles_and_six_hours()
    {
        var reader = new FakeReader { Articles = TwoArticles };
        var summarizer = new CountingSummarizer();
        var clock = new Clock();
        var service = Service(reader, summarizer, clock);

        await service.GetAsync("btc");
        await service.GetAsync("BTC");
        clock.Now += TimeSpan.FromMinutes(50);
        var reread = await service.GetAsync("BTC");

        Assert.Equal(2, reader.Reads);
        Assert.Equal(1, summarizer.Calls);
        Assert.Equal(TakeState.Ready, reread.Take.State);

        reader.Articles = [Article("Bitcoin miners sell"), .. TwoArticles];
        clock.Now += TimeSpan.FromMinutes(50);
        var young = await service.GetAsync("BTC");

        Assert.Equal(1, summarizer.Calls);
        Assert.Equal("Take 1", young.Take.Take?.Summary);

        clock.Now += TimeSpan.FromHours(6);
        var changed = await service.GetAsync("BTC");

        Assert.Equal(2, summarizer.Calls);
        Assert.Equal("Take 2", changed.Take.Take?.Summary);
    }

    [Fact]
    public void A_kept_take_points_at_the_same_articles_in_the_new_list()
    {
        var take = new CoinTake(
            "Record high, but ETF money left.",
            Sentiment.Mixed,
            [new Disagreement("High vs rout", [1, 2])],
            "fake",
            Start,
            Links: [new SummaryLink("Record high", 1), new SummaryLink("ETF money left", 2)],
            Downsides: [new NewsPoint("Outflows.", [2])]);
        var stored = new StoredTake(take, [.. TwoArticles.Select(a => a.Url)]);

        var moved = stored.RenumberedFor([Article("Bitcoin miners sell"), TwoArticles[1]]);

        Assert.Equal([2], Assert.Single(moved.Disagreements).ArticleNumbers);
        Assert.Equal(new SummaryLink("ETF money left", 2), Assert.Single(moved.Links));
        Assert.Equal([2], Assert.Single(moved.Downsides).ArticleNumbers);
        Assert.True(stored.IsFor(TwoArticles));
        Assert.False(stored.IsFor([TwoArticles[1]]));
    }

    /// <summary>Keeps saved news in memory, like the Postgres archive across a restart.</summary>
    private sealed class MemoryArchive : INewsArchive
    {
        public Dictionary<string, SavedNews> Latest { get; } = [];
        public int NewTakes { get; private set; }

        public Task SaveAsync(CoinNews news, StoredTake? take, bool newTake, CancellationToken ct = default)
        {
            Latest[news.Symbol] = new SavedNews(news, take);
            if (newTake) NewTakes++;
            return Task.CompletedTask;
        }

        public Task<SavedNews?> LatestAsync(Coin coin, CancellationToken ct = default) =>
            Task.FromResult(Latest.GetValueOrDefault(coin.Symbol));
    }

    [Fact]
    public async Task After_a_restart_saved_news_and_take_are_served_without_reading_or_asking_again()
    {
        var reader = new FakeReader { Articles = TwoArticles };
        var summarizer = new CountingSummarizer();
        var clock = new Clock();
        var archive = new MemoryArchive();
        await Service(reader, summarizer, clock, archive).GetAsync("BTC");

        clock.Now += TimeSpan.FromMinutes(10);
        var restarted = Service(reader, summarizer, clock, archive);
        var cached = await restarted.GetAsync("BTC");
        clock.Now += TimeSpan.FromHours(1);
        var reread = await restarted.GetAsync("BTC");

        Assert.Equal("Take 1", cached.Take.Take?.Summary);
        Assert.Equal(2, reader.Reads);
        Assert.Equal(1, summarizer.Calls);
        Assert.Equal("Take 1", reread.Take.Take?.Summary);
        Assert.Equal(1, archive.NewTakes);
    }

    [Fact]
    public async Task News_saved_before_the_key_was_added_is_read_again_for_a_take()
    {
        var reader = new FakeReader { Articles = TwoArticles };
        var archive = new MemoryArchive();
        await Service(reader, new CountingSummarizer(isConfigured: false), new Clock(), archive).GetAsync("BTC");

        var withKey = await Service(reader, new CountingSummarizer(), new Clock(), archive).GetAsync("BTC");

        Assert.Equal(TakeState.Ready, withKey.Take.State);
    }

    [Fact]
    public async Task Callers_at_the_same_time_share_one_load()
    {
        var reader = new FailingOnceReader();
        var service = Service(reader, new CountingSummarizer(), new Clock());

        var both = Task.WhenAll(service.GetAsync("BTC"), service.RefreshAsync("BTC"));
        reader.FirstRead.SetResult(new NewsReadResult(Start, new Dictionary<string, IReadOnlyList<NewsArticle>> { ["BTC"] = TwoArticles }, []));
        await both;

        Assert.Equal(1, reader.Reads);
    }

    [Fact]
    public async Task Refresh_reads_the_feeds_even_when_the_news_is_fresh()
    {
        var reader = new FakeReader { Articles = TwoArticles };
        var service = Service(reader, new CountingSummarizer(), new Clock());

        await service.GetAsync("BTC");
        await service.RefreshAsync("BTC");
        await service.GetAsync("BTC");

        Assert.Equal(2, reader.Reads);
    }

    [Fact]
    public async Task Take_states_explain_why_there_is_no_take()
    {
        var clock = new Clock();

        var noKey = await Service(new FakeReader { Articles = TwoArticles }, new CountingSummarizer(isConfigured: false), clock).GetAsync("BTC");
        var noNews = await Service(new FakeReader(), new CountingSummarizer(), clock).GetAsync("BTC");
        var failed = await Service(new FakeReader { Articles = TwoArticles }, new CountingSummarizer(fails: true), clock).GetAsync("BTC");

        Assert.Equal(TakeState.NotConfigured, noKey.Take.State);
        Assert.Equal(2, noKey.Articles.Count);
        Assert.Equal(TakeState.NoNews, noNews.Take.State);
        Assert.Equal(TakeState.Error, failed.Take.State);
        Assert.Equal("Claude could not be reached.", failed.Take.Error);
    }

    [Fact]
    public async Task A_failed_take_is_retried_after_a_minute()
    {
        var reader = new FakeReader { Articles = TwoArticles };
        var summarizer = new CountingSummarizer(fails: true);
        var clock = new Clock();
        var service = Service(reader, summarizer, clock);

        await service.GetAsync("BTC");
        clock.Now += TimeSpan.FromMinutes(2);
        await service.GetAsync("BTC");

        Assert.Equal(2, summarizer.Calls);
    }

    private sealed class FailingOnceReader : INewsReader
    {
        public TaskCompletionSource<NewsReadResult> FirstRead { get; } = new();
        public int Reads { get; private set; }

        public Task<NewsReadResult> ReadAsync(IReadOnlyList<Coin> coins, CancellationToken ct = default) =>
            ++Reads == 1 ? FirstRead.Task : Task.FromResult(new NewsReadResult(Start, coins.ToDictionary(c => c.Symbol, _ => TwoArticles), []));
    }

    [Fact]
    public async Task A_read_that_fails_after_its_caller_left_is_not_served_from_the_cache()
    {
        var reader = new FailingOnceReader();
        var service = Service(reader, new CountingSummarizer(), new Clock());
        using var gaveUp = new CancellationTokenSource();

        var first = service.GetAsync("BTC", gaveUp.Token);
        await gaveUp.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        await Task.Run(() => reader.FirstRead.SetException(new HttpRequestException("feeds down"))); // the load ends before this returns

        var second = await service.GetAsync("BTC");

        Assert.Equal(2, reader.Reads);
        Assert.Equal(2, second.Articles.Count);
    }

    [Theory]
    [InlineData("BTC", true)]
    [InlineData("eth", true)]
    [InlineData("<script>", false)]
    [InlineData("", false)]
    [InlineData("ABCDEFGHIJKLMNOP", false)]
    public void Tickers_are_letters_and_digits(string symbol, bool isTicker) => Assert.Equal(isTicker, KnownCoins.IsTicker(symbol));
}
