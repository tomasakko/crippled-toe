namespace CrippledToe.Portfolio.Bitvavo;

/// <summary>
/// Bitvavo settings, bound from <c>Exchanges:Bitvavo</c>. The key and secret never go in a file in the
/// repo: keep them in .NET user secrets (development) or environment variables (a server).
/// </summary>
public sealed class BitvavoOptions
{
    public const string SectionName = "Exchanges:Bitvavo";

    /// <summary>A key with only the View permission. Empty means Bitvavo is not connected.</summary>
    public string ApiKey { get; set; } = "";

    public string ApiSecret { get; set; } = "";

    public Uri BaseUrl { get; set; } = new("https://api.bitvavo.com/v2/");

    /// <summary>How long Bitvavo accepts a signed request after its timestamp, in milliseconds (max 60000).</summary>
    public int AccessWindowMs { get; set; } = 10_000;

    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>How long the full list of 24h tickers is reused. Prices go live over SignalR in phase 4.</summary>
    public TimeSpan TickerCacheDuration { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>How long daily candles (for the 1W and 1Y change) are reused per market.</summary>
    public TimeSpan CandleCacheDuration { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>How long coin names from <c>/assets</c> are reused.</summary>
    public TimeSpan AssetCacheDuration { get; set; } = TimeSpan.FromHours(12);

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(ApiSecret);
}
