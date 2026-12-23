namespace CrippledToe.Portfolio.Kraken;

/// <summary>Kraken settings, bound from <c>Exchanges:Kraken</c>. The key is entered in the app only.</summary>
public sealed class KrakenOptions
{
    public const string SectionName = "Exchanges:Kraken";

    public Uri BaseUrl { get; set; } = new("https://api.kraken.com/");

    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(15);
}
