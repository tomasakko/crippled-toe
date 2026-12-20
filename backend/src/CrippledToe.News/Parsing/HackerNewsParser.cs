using System.Text.Json;
using System.Text.Json.Serialization;

namespace CrippledToe.News.Parsing;

/// <summary>Reads a Hacker News (Algolia) search answer into <see cref="FeedItem"/>s that link to the HN discussion.</summary>
internal static class HackerNewsParser
{
    internal const string DiscussionUrl = "https://news.ycombinator.com/item?id=";

    public static async Task<IReadOnlyList<FeedItem>> ParseAsync(Stream stream, CancellationToken ct)
    {
        var answer = await JsonSerializer.DeserializeAsync<SearchAnswer>(stream, cancellationToken: ct).ConfigureAwait(false)
                     ?? throw new FormatException("Empty Hacker News answer.");
        return answer.Hits
            .Where(h => long.TryParse(h.ObjectId, out _) && !string.IsNullOrWhiteSpace(h.Title))
            .Select(h => new FeedItem(
                TextCleaner.ToPlainText(h.Title), new Uri(DiscussionUrl + h.ObjectId), h.CreatedAt,
                Summary: null, SourceName: null, Categories: []))
            .ToList();
    }

    private sealed record SearchAnswer([property: JsonPropertyName("hits")] IReadOnlyList<Hit> Hits);

    private sealed record Hit(
        [property: JsonPropertyName("objectID")] string? ObjectId,
        [property: JsonPropertyName("title")] string? Title,
        [property: JsonPropertyName("created_at")] DateTimeOffset? CreatedAt);
}
