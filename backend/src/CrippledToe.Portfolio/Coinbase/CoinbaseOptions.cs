namespace CrippledToe.Portfolio.Coinbase;

/// <summary>Coinbase settings, bound from <c>Exchanges:Coinbase</c>. The key is entered in the app only.</summary>
public sealed class CoinbaseOptions
{
    public const string SectionName = "Exchanges:Coinbase";

    public Uri BaseUrl { get; set; } = new("https://api.coinbase.com/");

    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(15);
}
