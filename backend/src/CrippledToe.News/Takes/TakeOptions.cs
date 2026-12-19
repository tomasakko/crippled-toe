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

    /// <summary>How long a coin's news is reused before the feeds are read again.</summary>
    public TimeSpan NewsCacheDuration { get; set; } = TimeSpan.FromMinutes(15);
}

public enum TakeSource
{
    Claude,
    Demo,
}
