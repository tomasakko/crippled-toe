namespace CrippledToe.News.Parsing;

/// <summary>One item as read from a feed, before cleaning, tagging and dedupe.</summary>
internal sealed record FeedItem(
    string Title,
    Uri Url,
    DateTimeOffset? PublishedAt,
    string? Summary,
    string? SourceName,
    IReadOnlyList<string> Categories);
