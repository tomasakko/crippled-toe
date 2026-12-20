using CrippledToe.News.Parsing;

namespace CrippledToe.News.Tests;

public class FeedParserTests
{
    [Fact]
    public void Rss_reads_items_and_skips_ones_without_title_or_link()
    {
        var items = FeedParser.Parse(Fixture.Read("publisher-rss.xml"));

        Assert.Equal(4, items.Count);
        var first = items[0];
        Assert.Equal("Bitcoin's rally stalls near $45K", first.Title); // double-encoded entity decoded
        Assert.Equal("Traders took profits after a strong week.", first.Summary); // HTML and WordPress footer gone
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 11, 40, 30, TimeSpan.Zero), first.PublishedAt);
        Assert.Equal(["Markets"], first.Categories);
    }

    [Fact]
    public void Rss_falls_back_to_permalink_guid()
    {
        var items = FeedParser.Parse(Fixture.Read("publisher-rss.xml"));
        Assert.Equal("https://example.com/news/solana-quantum", items[1].Url.ToString());
    }

    [Fact]
    public void Rss_reads_google_news_source_element()
    {
        var items = FeedParser.Parse(Fixture.Read("google-news.xml"));
        Assert.Equal("Reuters", items[1].SourceName);
    }

    [Fact]
    public void YouTube_feed_uses_media_description_as_summary()
    {
        var item = Assert.Single(FeedParser.Parse(Fixture.Read("youtube.xml")));
        Assert.Equal("https://www.youtube.com/watch?v=abc123", item.Url.AbsoluteUri);
        Assert.StartsWith("We look at ETF outflows", item.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void Atom_uses_alternate_link_and_published_date()
    {
        var item = Assert.Single(FeedParser.Parse(Fixture.Read("atom.xml")));
        Assert.Equal("Cardano & Kaspa both upgrade", item.Title);
        Assert.Equal("https://atom.example/post/1", item.Url.ToString());
        Assert.Equal("Two chains, one week.", item.Summary);
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 8, 0, 0, TimeSpan.Zero), item.PublishedAt);
        Assert.Equal(["ADA"], item.Categories);
    }

    [Fact]
    public void Rdf_items_in_rss1_namespace_are_read()
    {
        var item = Assert.Single(FeedParser.Parse(Fixture.Read("rdf.xml")));
        Assert.Equal("XRP Ledger vote passes", item.Title);
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 5, 30, 0, TimeSpan.Zero), item.PublishedAt);
    }

    [Fact]
    public void Dtd_with_external_entity_is_not_resolved()
    {
        const string xml = """
            <?xml version="1.0"?>
            <!DOCTYPE rss [<!ENTITY xxe SYSTEM "file:///etc/passwd">]>
            <rss version="2.0"><channel><item><title>Safe</title><link>https://x.example/a</link></item></channel></rss>
            """;
        var item = Assert.Single(FeedParser.Parse(xml));
        Assert.Equal("Safe", item.Title);
    }
}
