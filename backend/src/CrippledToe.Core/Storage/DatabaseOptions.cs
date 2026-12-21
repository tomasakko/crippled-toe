namespace CrippledToe.Core.Storage;

public enum DatabaseMode
{
    /// <summary>The backend downloads Postgres once and runs it itself: nothing to install.</summary>
    Embedded,

    /// <summary>A Postgres server you run, at <see cref="DatabaseOptions.ConnectionString"/>.</summary>
    External,

    /// <summary>No database: JSON files in the data folder, and news only kept in memory.</summary>
    Files,
}

/// <summary>Where the backend stores its data, bound from <c>Database</c>.</summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    public DatabaseMode Mode { get; set; } = DatabaseMode.Embedded;

    /// <summary>For <see cref="DatabaseMode.External"/>, e.g. <c>Host=localhost;Username=crippled_toe;Password=...</c>.</summary>
    public string? ConnectionString { get; set; }

    /// <summary>The Postgres major version the embedded server runs.</summary>
    public string EmbeddedVersion { get; set; } = "17";

    /// <summary>The first start downloads Postgres (about 25 MB), so give it time.</summary>
    public TimeSpan EmbeddedStartupTimeout { get; set; } = TimeSpan.FromMinutes(2);
}
