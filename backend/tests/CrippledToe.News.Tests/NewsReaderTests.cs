using System.Collections.Concurrent;
using System.Net;
using CrippledToe.News.Sources;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CrippledToe.News.Tests;

public class NewsReaderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 13, 0, 0, TimeSpan.Zero);

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>Answers each URL with queued responses; unknown URLs get 404.</summary>
    private sealed class FakeHandler : HttpMessageHandler
    {
        public Dictionary<string, Queue<Func<HttpResponseMessage>>> Routes { get; } = [];
        // Feeds are fetched in parallel, so requests are recorded from several threads.
        public ConcurrentQueue<string> Requests { get; } = new();

        public void Add(string urlPrefix, params Func<HttpResponseMessage>[] responses) =>
            Routes[urlPrefix] = new Queue<Func<HttpResponseMessage>>(responses);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var url = request.RequestUri!.AbsoluteUri;
            Requests.Enqueue(url);
            var route = Routes.FirstOrDefault(r => url.StartsWith(r.Key, StringComparison.Ordinal));
            var response = route.Value is { Count: > 0 } queue
                ? (queue.Count > 1 ? queue.Dequeue() : queue.Peek())()
                : new HttpResponseMessage(HttpStatusCode.NotFound);
            return Task.FromResult(response);
        }
    }

    private static Func<HttpResponseMessage> Xml(string fixture) =>
        () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Fixture.Read(fixture)) };

    private static Func<HttpResponseMessage> Status(HttpStatusCode code) => () =>
    {
        var response = new HttpResponseMessage(code);
        if (code == HttpStatusCode.TooManyRequests) response.Headers.RetryAfter = new(TimeSpan.Zero);
        return response;
    };

    private static INewsReader Build(FakeHandler handler)
    {
        var services = new ServiceCollection()
            .AddSingleton<TimeProvider>(new FixedClock())
            .AddNewsReader(configure: o =>
            {
                o.Feeds =
                [
                    new() { Name = "Example", Url = "https://example.com/rss" },
                    new() { Name = "Broken", Url = "https://broken.example/rss" },
                    new() { Name = "Off", Url = "https://off.example/rss", Enabled = false },
                ];
                o.YouTube.Channels = [new() { Name = "Example", ChannelId = "UCexample" }];
            });
        services.AddHttpClient(FeedFetcher.ClientName).ConfigurePrimaryHttpMessageHandler(() => handler);
        return services.BuildServiceProvider().GetRequiredService<INewsReader>();
    }

    [Fact]
    public async Task Merges_feeds_and_google_into_news_per_coin()
    {
        var handler = new FakeHandler();
        handler.Add("https://example.com/rss", Xml("publisher-rss.xml"));
        handler.Add("https://broken.example/rss", Status(HttpStatusCode.InternalServerError));
        handler.Add("https://news.google.com/rss/search?q=%22Bitcoin%22", Xml("google-news.xml"));
        handler.Add("https://news.google.com/rss/search?q=%22Solana%22",
            () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<rss><channel/></rss>") });

        var reader = Build(handler);
        var result = await reader.ReadAsync([KnownCoins.Find("BTC"), KnownCoins.Find("SOL")]);

        // Bitcoin: the publisher's copy of the rally story (with summary) wins over Google's,
        // the Reuters story comes from Google, the converter page and the off-topic item are dropped.
        var btc = result.ByCoin["BTC"];
        Assert.Equal(["Bitcoin's rally stalls near $45K", "Bitcoin likely to remain subdued next year"], btc.Select(a => a.Title));
        Assert.Equal("Example", btc[0].Source);
        Assert.NotNull(btc[0].Summary);
        Assert.Equal(["rss:Example", "google:BTC"], btc[0].FoundVia);
        Assert.Equal("Reuters", btc[1].Source);

        // Solana comes from the publisher feed; the month-old Ethereum item and "Canada" don't show up anywhere.
        Assert.Equal(["Solana sets date for post-quantum signatures"], result.ByCoin["SOL"].Select(a => a.Title));

        // The broken feed is reported, not thrown; the disabled one is never requested.
        Assert.Contains(result.Sources, s => s is { Id: "rss:Broken", Ok: false, Error: "HTTP 500 Internal Server Error" });
        Assert.Contains(result.Sources, s => s is { Id: "google:BTC", Ok: true, ItemCount: 4 });
        Assert.DoesNotContain(handler.Requests, u => u.Contains("off.example", StringComparison.Ordinal));
        Assert.Equal(Now, result.FetchedAt);
    }

    [Fact]
    public async Task Reads_youtube_channels_as_a_source()
    {
        var handler = new FakeHandler();
        handler.Add("https://www.youtube.com/feeds/videos.xml?channel_id=UCexample", Xml("youtube.xml"));

        var result = await Build(handler).ReadAsync([KnownCoins.Find("BTC")]);

        var video = Assert.Single(result.ByCoin["BTC"], a => a.FoundVia.Contains("youtube:Example"));
        Assert.Equal("YouTube · Example", video.Source);
        Assert.Contains(result.Sources, s => s is { Id: "youtube:Example", Ok: true, ItemCount: 1 });
    }

    [Fact]
    public async Task Reuses_a_feed_downloaded_moments_ago()
    {
        var handler = new FakeHandler();
        handler.Add("https://example.com/rss", Xml("publisher-rss.xml"));
        var reader = Build(handler);

        await reader.ReadAsync([KnownCoins.Find("SOL")]);
        await reader.ReadAsync([KnownCoins.Find("BTC")]);

        Assert.Equal(1, handler.Requests.Count(u => u == "https://example.com/rss"));
    }

    [Fact]
    public async Task Retries_after_429()
    {
        var handler = new FakeHandler();
        handler.Add("https://example.com/rss", Status(HttpStatusCode.TooManyRequests), Xml("publisher-rss.xml"));

        var result = await Build(handler).ReadAsync([KnownCoins.Find("SOL")]);

        Assert.Contains(result.Sources, s => s is { Id: "rss:Example", Ok: true });
        Assert.Equal(2, handler.Requests.Count(u => u == "https://example.com/rss"));
    }

    [Fact]
    public async Task Gives_up_after_max_retries()
    {
        var handler = new FakeHandler();
        handler.Add("https://example.com/rss", Status(HttpStatusCode.TooManyRequests));

        var result = await Build(handler).ReadAsync([KnownCoins.Find("SOL")]);

        Assert.Contains(result.Sources, s => s is { Id: "rss:Example", Ok: false, Error: "HTTP 429 Too Many Requests" });
        Assert.Equal(3, handler.Requests.Count(u => u == "https://example.com/rss"));
    }

    [Fact]
    public async Task An_oversized_feed_fails_alone()
    {
        var handler = new FakeHandler();
        var huge = new string(' ', (int)FeedFetcher.MaxFeedBytes + 1);
        handler.Add("https://example.com/rss", () => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<rss><channel>" + huge + "</channel></rss>"),
        });
        handler.Add("https://broken.example/rss", Xml("publisher-rss.xml"));

        var result = await Build(handler).ReadAsync([new Coin("BTC", "Bitcoin")]);

        var example = result.Sources.Single(s => s.Id == "rss:Example");
        Assert.False(example.Ok);
        Assert.Contains("larger than", example.Error, StringComparison.Ordinal);
        Assert.True(result.Sources.Single(s => s.Id == "rss:Broken").Ok);
    }

    [Fact]
    public void Google_search_url_and_title_cleanup()
    {
        var url = GoogleNewsSource.SearchUrl(KnownCoins.Find("KAS"), new GoogleNewsOptions());
        Assert.Equal("https://news.google.com/rss/search?q=%22Kaspa%22%20when%3A2d&hl=en-US&gl=US&ceid=US:en", url);
        Assert.Equal("Bitcoin likely to remain subdued", GoogleNewsSource.StripSourceSuffix("Bitcoin likely to remain subdued - Reuters", "Reuters"));
        Assert.Equal("A - B", GoogleNewsSource.StripSourceSuffix("A - B", "Reuters"));
    }

    [Fact]
    public void Config_lists_replace_defaults_instead_of_adding_to_them()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["News:Feeds:0:Name"] = "Only",
                ["News:Feeds:0:Url"] = "https://only.example/rss",
            })
            .Build();
        var options = new ServiceCollection().AddNewsReader(config).BuildServiceProvider()
            .GetRequiredService<Microsoft.Extensions.Options.IOptions<NewsReaderOptions>>().Value;

        Assert.Equal(["Only"], options.Feeds.Select(f => f.Name));
        Assert.NotEmpty(options.BlockedTitlePatterns);
    }
}
