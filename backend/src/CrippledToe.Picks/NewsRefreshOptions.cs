namespace CrippledToe.Picks;

/// <summary>The background news refresh, bound from <c>NewsRefresh</c>.</summary>
public sealed class NewsRefreshOptions
{
    public const string SectionName = "NewsRefresh";

    public bool Enabled { get; set; } = true;

    /// <summary>How often the news of your coins and the well-known ones is read. The feeds are free.</summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>Wait after the backend starts, so the first refresh doesn't slow down opening the app.</summary>
    public TimeSpan FirstRunAfter { get; set; } = TimeSpan.FromMinutes(1);
}
