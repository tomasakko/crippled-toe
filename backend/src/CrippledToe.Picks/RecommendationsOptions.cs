namespace CrippledToe.Picks;

/// <summary>
/// Turns picks and money rules off for an information-only build: concrete buy amounts count as
/// licensed investment advice under MiCA, so a public release runs with <c>Recommendations:Enabled=false</c>.
/// </summary>
public sealed class RecommendationsOptions
{
    public const string SectionName = "Recommendations";

    public bool Enabled { get; set; } = true;
}
