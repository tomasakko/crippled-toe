using System.Xml;
using System.Xml.Linq;

namespace CrippledToe.News.Parsing;

/// <summary>Reads RSS 2.0, RSS 1.0 (RDF) and Atom feeds into <see cref="FeedItem"/>s.</summary>
internal static class FeedParser
{
    private static readonly XNamespace Atom = "http://www.w3.org/2005/Atom";
    private static readonly XNamespace Content = "http://purl.org/rss/1.0/modules/content/";
    private static readonly XNamespace Dc = "http://purl.org/dc/elements/1.1/";
    private static readonly XNamespace Media = "http://search.yahoo.com/mrss/";

    private static readonly XmlReaderSettings Settings = new()
    {
        DtdProcessing = DtdProcessing.Ignore, // never resolve DTDs or external entities
        XmlResolver = null,
        IgnoreComments = true,
        Async = true,
    };

    public static async Task<IReadOnlyList<FeedItem>> ParseAsync(Stream stream, CancellationToken ct)
    {
        using var reader = XmlReader.Create(stream, Settings);
        var doc = await XDocument.LoadAsync(reader, LoadOptions.None, ct).ConfigureAwait(false);
        return Parse(doc);
    }

    public static IReadOnlyList<FeedItem> Parse(string xml)
    {
        using var reader = XmlReader.Create(new StringReader(xml), Settings);
        return Parse(XDocument.Load(reader));
    }

    private static List<FeedItem> Parse(XDocument doc)
    {
        var root = doc.Root ?? throw new FormatException("Feed has no root element.");
        var isAtom = root.Name == Atom + "feed";
        // RSS 2.0 items have no namespace; RSS 1.0 items live in the RSS 1.0 namespace.
        var entries = isAtom
            ? root.Elements(Atom + "entry")
            : root.Descendants().Where(e => e.Name.LocalName == "item");

        var items = new List<FeedItem>();
        foreach (var entry in entries)
        {
            var item = isAtom ? ReadAtomEntry(entry) : ReadRssItem(entry);
            if (item is not null) items.Add(item);
        }
        return items;
    }

    private static FeedItem? ReadRssItem(XElement item)
    {
        var title = TextCleaner.ToPlainText(Child(item, "title"));
        var link = Child(item, "link");
        if (string.IsNullOrWhiteSpace(link))
        {
            // Some feeds only give a permalink guid.
            var guid = item.Elements().FirstOrDefault(e => e.Name.LocalName == "guid");
            if (guid is not null && (string?)guid.Attribute("isPermaLink") != "false") link = guid.Value;
        }
        if (title.Length == 0 || !TryUrl(link, out var url)) return null;

        var summary = Child(item, "description") ?? (string?)item.Element(Content + "encoded");
        var date = Child(item, "pubDate") ?? (string?)item.Element(Dc + "date");
        var categories = item.Elements()
            .Where(e => e.Name.LocalName is "category" || e.Name == Dc + "subject")
            .Select(e => e.Value.Trim())
            .Where(c => c.Length > 0)
            .ToList();

        return new FeedItem(
            title,
            url,
            FeedDate.TryParse(date),
            TextCleaner.ToSummary(summary),
            NullIfEmpty(Child(item, "source")),
            categories);
    }

    private static FeedItem? ReadAtomEntry(XElement entry)
    {
        var title = TextCleaner.ToPlainText((string?)entry.Element(Atom + "title"));
        var links = entry.Elements(Atom + "link").ToList();
        var link = links.FirstOrDefault(l => (string?)l.Attribute("rel") is null or "alternate") ?? links.FirstOrDefault();
        if (title.Length == 0 || !TryUrl((string?)link?.Attribute("href"), out var url)) return null;

        // YouTube puts the video description in media:group/media:description.
        var summary = (string?)entry.Element(Atom + "summary") ?? (string?)entry.Element(Atom + "content")
            ?? (string?)entry.Element(Media + "group")?.Element(Media + "description");
        var date = (string?)entry.Element(Atom + "published") ?? (string?)entry.Element(Atom + "updated");
        var categories = entry.Elements(Atom + "category")
            .Select(c => ((string?)c.Attribute("label") ?? (string?)c.Attribute("term") ?? "").Trim())
            .Where(c => c.Length > 0)
            .ToList();

        return new FeedItem(title, url, FeedDate.TryParse(date), TextCleaner.ToSummary(summary), null, categories);
    }

    /// <summary>First child with this local name, in any namespace (feeds are loose about namespaces).</summary>
    private static string? Child(XElement parent, string localName) =>
        parent.Elements().FirstOrDefault(e => e.Name.LocalName == localName)?.Value;

    private static bool TryUrl(string? value, out Uri url)
    {
        url = null!;
        return !string.IsNullOrWhiteSpace(value)
            && Uri.TryCreate(value.Trim(), UriKind.Absolute, out url!)
            && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp);
    }

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
