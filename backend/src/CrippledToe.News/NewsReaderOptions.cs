namespace CrippledToe.News;

/// <summary>Settings for the news reader, bound from the "News" config section.</summary>
public sealed class NewsReaderOptions
{
    public const string SectionName = "News";

    /// <summary>Publisher RSS/Atom feeds; defaults to <see cref="DefaultFeeds"/>. Every item is tagged with the coins it mentions.</summary>
    public List<FeedOptions> Feeds { get; set; } = [];

    public GoogleNewsOptions GoogleNews { get; set; } = new();

    public YouTubeOptions YouTube { get; set; } = new();

    public HackerNewsOptions HackerNews { get; set; } = new();

    /// <summary>Articles older than this are dropped.</summary>
    public TimeSpan MaxAge { get; set; } = TimeSpan.FromDays(3);

    /// <summary>Newest articles kept per coin.</summary>
    public int MaxArticlesPerCoin { get; set; } = 20;

    /// <summary>Token overlap (0 to 1) above which two headlines count as the same story.</summary>
    public double DuplicateTitleSimilarity { get; set; } = 0.8;

    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>How long a downloaded feed is reused, e.g. while reading news for several coins in a row.</summary>
    public TimeSpan FeedCacheDuration { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Requests at the same time, so we stay polite to the feeds.</summary>
    public int MaxParallelRequests { get; set; } = 4;

    /// <summary>Retries after HTTP 429 or 503, waiting for Retry-After (capped) or a short back-off.</summary>
    public int MaxRetries { get; set; } = 2;

    public string UserAgent { get; set; } = "CrippledToe/0.1 (personal news reader)";

    /// <summary>Case-insensitive regexes; a headline matching any of them is dropped.</summary>
    public List<string> BlockedTitlePatterns { get; set; } = [];

    // Config binding appends to list defaults instead of replacing them, so the lists start
    // empty and get their defaults here, only when config left them empty.
    public void ApplyDefaults()
    {
        if (Feeds.Count == 0) Feeds = DefaultFeeds();
        if (YouTube.Channels.Count == 0) YouTube.Channels = YouTubeOptions.DefaultChannels();
        if (BlockedTitlePatterns.Count == 0) BlockedTitlePatterns = DefaultBlockedTitlePatterns();
    }

    public static List<string> DefaultBlockedTitlePatterns() =>
    [
        @"^Convert \d",              // exchange converter pages ("Convert 5 CRC to KAS")
        @"\bprice (today|live|chart)\b",
        @"\blive price\b",
        @"\blive exchange rate\b",       // "1 SOL to RTM - ... Live Exchange Rate"
        @"\bprice at \w+ \d{1,2}, \d{4}\b", // auto-generated "XRP price at Dec 18, 2026 ..." pages
        @"^\[?(sponsored|press release)\]?\b",
    ];

    public static List<FeedOptions> DefaultFeeds() =>
    [
        new() { Name = "Cointelegraph", Url = "https://cointelegraph.com/rss" },
        new() { Name = "Decrypt", Url = "https://decrypt.co/feed" },
        new() { Name = "The Block", Url = "https://www.theblock.co/rss.xml" },
        new() { Name = "CryptoSlate", Url = "https://cryptoslate.com/feed/" },
        new() { Name = "Cryptonews", Url = "https://cryptonews.com/news/feed/" },
        new() { Name = "U.Today", Url = "https://u.today/rss" },
        new() { Name = "Bitcoin Magazine", Url = "https://bitcoinmagazine.com/feed" },
        // CoinDesk answered 429 to plain requests from a server (18 Dec 2026); its stories still arrive via Google News.
        new() { Name = "CoinDesk", Url = "https://www.coindesk.com/arc/outboundfeeds/rss/", Enabled = false },
        // Reddit-like community talk, since Reddit closed its feeds and API (Nov 2026). lemmy.world asks for
        // at most one request a minute; the 5-minute feed cache keeps well under that.
        new() { Name = "Lemmy c/cryptocurrency", Url = "https://lemmy.world/feeds/c/cryptocurrency.xml?sort=New" },
        new() { Name = "Lemmy c/bitcoin", Url = "https://lemmy.world/feeds/c/bitcoin.xml?sort=New" },
        // Official coin forums (Discourse). Topics rarely name the coin, so each feed counts for its own coin,
        // and only its newest topics, so a busy forum can't push the news out of the list.
        new() { Name = "Delving Bitcoin", Url = "https://delvingbitcoin.org/latest.rss", Coin = "BTC", MaxItems = ForumMaxItems },
        new() { Name = "Ethereum Research", Url = "https://ethresear.ch/latest.rss", Coin = "ETH", MaxItems = ForumMaxItems },
        new() { Name = "Solana Forum", Url = "https://forum.solana.com/latest.rss", Coin = "SOL", MaxItems = ForumMaxItems },
        new() { Name = "Cardano Forum", Url = "https://forum.cardano.org/latest.rss", Coin = "ADA", MaxItems = ForumMaxItems },
    ];

    private const int ForumMaxItems = 5;
}

public sealed class FeedOptions
{
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    public bool Enabled { get; set; } = true;

    /// <summary>Ticker every item counts for, for a feed about one coin (e.g. its forum). Null: tag by mentions.</summary>
    public string? Coin { get; set; }

    /// <summary>Keep only this many newest items of the feed. Null: keep all.</summary>
    public int? MaxItems { get; set; }
}

/// <summary>
/// Hacker News stories per coin through the free, official Algolia search API (no key). Only stories whose
/// headline names the coin count, and only those with some votes, so throwaway posts stay out.
/// </summary>
public sealed class HackerNewsOptions
{
    public bool Enabled { get; set; } = true;

    public int MinPoints { get; set; } = 5;

    public int MaxResults { get; set; } = 20;

    public static string SearchUrl(Coin coin, HackerNewsOptions o) =>
        "https://hn.algolia.com/api/v1/search_by_date?tags=story"
        + $"&query={Uri.EscapeDataString(coin.Name)}"
        + $"&numericFilters={Uri.EscapeDataString($"points>={o.MinPoints}")}"
        + $"&hitsPerPage={o.MaxResults}";
}

public sealed class GoogleNewsOptions
{
    /// <summary>One Google News RSS search per coin. Not an official API: fine for personal use.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Search window in days (the "when:Nd" operator).</summary>
    public int Days { get; set; } = 2;

    public string Language { get; set; } = "en-US";
    public string Country { get; set; } = "US";

    /// <summary>
    /// Google answers 429 to bursts, so searches run one at a time by default.
    /// </summary>
    public int MaxParallelRequests { get; set; } = 1;

    /// <summary>
    /// Count a search result for its coin only when the headline names the coin. Google matches page
    /// text, so without this a "Cardano" search also returns pages that only mention it in a sidebar.
    /// </summary>
    public bool RequireCoinInHeadline { get; set; } = true;
}

/// <summary>
/// Video titles and descriptions from YouTube channels, through the free public channel feed (no API key,
/// no quota). Reddit closed its RSS feeds on 13 Nov 2026 and its public API to new apps, so it is not a source.
/// </summary>
public sealed class YouTubeOptions
{
    public bool Enabled { get; set; } = true;

    public List<YouTubeChannel> Channels { get; set; } = [];

    public static string FeedUrl(string channelId) =>
        $"https://www.youtube.com/feeds/videos.xml?channel_id={Uri.EscapeDataString(channelId)}";

    // Checked live 20 Dec 2026; a mix of analysis, news and one hype channel, so the take can weigh them.
    public static List<YouTubeChannel> DefaultChannels() =>
    [
        new() { Name = "Coin Bureau", ChannelId = "UCqK_GSMbpiV8spgD3ZGloSw" },
        new() { Name = "Benjamin Cowen", ChannelId = "UCRvqjQPSeaWn-uEx-w0XOIg" },
        new() { Name = "Bankless", ChannelId = "UCAl9Ld79qaZxp9JzEOwd3aA" },
        new() { Name = "The Defiant", ChannelId = "UCL0J4MLEdLP0-UyLu0hCktg" },
        new() { Name = "Altcoin Daily", ChannelId = "UCbLhGKVY-bJPcawebgtNfbw" },
    ];
}

public sealed class YouTubeChannel
{
    public string Name { get; set; } = "";
    public string ChannelId { get; set; } = "";
    public bool Enabled { get; set; } = true;
}
