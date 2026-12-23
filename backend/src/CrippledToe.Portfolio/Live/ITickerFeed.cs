namespace CrippledToe.Portfolio.Live;

/// <summary>Where live prices come from: the exchanges' public WebSockets, or a simulation for demos and tests.</summary>
internal interface ITickerFeed
{
    /// <summary>
    /// Streams prices for the coins in <paramref name="watchList"/> until <paramref name="ct"/> is cancelled,
    /// following changes to the list. Handles its own reconnects; never throws except on cancellation.
    /// </summary>
    Task RunAsync(WatchList watchList, Func<PriceTick, ValueTask> onTick, CancellationToken ct);
}
