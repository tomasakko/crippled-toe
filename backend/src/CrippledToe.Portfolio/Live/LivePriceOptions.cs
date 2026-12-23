namespace CrippledToe.Portfolio.Live;

/// <summary>Live price settings, bound from <c>LivePrices</c>.</summary>
public sealed class LivePriceOptions
{
    public const string SectionName = "LivePrices";

    /// <summary><c>Bitvavo</c> (its public WebSocket, plus Kraken's for coins Bitvavo doesn't sell; no key) or <c>Simulated</c> (a random walk from the latest REST price).</summary>
    public LivePriceSource Source { get; set; } = LivePriceSource.Bitvavo;

    public Uri BitvavoWebSocketUrl { get; set; } = new("wss://ws.bitvavo.com/v2/");

    public Uri KrakenWebSocketUrl { get; set; } = new("wss://ws.kraken.com/v2");

    /// <summary>Longest wait between reconnect attempts; the wait doubles from one second up to this.</summary>
    public TimeSpan MaxReconnectDelay { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Reconnect when nothing arrives for this long. Catches connections that died without closing,
    /// which would otherwise freeze prices silently.
    /// </summary>
    public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>How often the simulation moves each price.</summary>
    public TimeSpan SimulatedInterval { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>Most coins one app connection may watch.</summary>
    public int MaxSymbolsPerWatcher { get; set; } = 50;
}

public enum LivePriceSource
{
    Bitvavo,
    Simulated,
}
