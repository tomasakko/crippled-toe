namespace CrippledToe.News.Takes;

/// <summary>Settings for the per-coin LLM take, bound from the "Takes" config section.</summary>
public sealed class TakeOptions
{
    public const string SectionName = "Takes";

    /// <summary>Claude (default) or Demo, which writes a fake take from the headlines without an API key.</summary>
    public TakeSource Source { get; set; } = TakeSource.Claude;

    public string Model { get; set; } = "claude-haiku-5-5";

    /// <summary>Set with user secrets (<c>Anthropic:ApiKey</c>) or the ANTHROPIC_API_KEY environment variable.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Regulation and tax news from this country counts as relevant.</summary>
    public string Country { get; set; } = "the Netherlands";

    public int MaxOutputTokens { get; set; } = 4000;

    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>
    /// How long a coin's news is served before opening it reads the feeds again. A bit longer than
    /// <c>NewsRefresh:Interval</c>, so the background refresh keeps the app from waiting on the feeds.
    /// </summary>
    public TimeSpan NewsCacheDuration { get; set; } = TimeSpan.FromMinutes(45);

    /// <summary>
    /// A new take is asked only when the articles changed and the last take is at least this old; until then the
    /// last take stays, numbered for the new article list. Four takes a day per coin keeps Haiku at about €1–2 a month.
    /// </summary>
    public TimeSpan TakeRefreshAfter { get; set; } = TimeSpan.FromHours(6);
}

public enum TakeSource
{
    Claude,
    Demo,
}
