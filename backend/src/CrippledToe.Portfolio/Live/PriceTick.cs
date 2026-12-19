namespace CrippledToe.Portfolio.Live;

/// <summary>A live euro price for one coin. What the SignalR price hub sends to the app.</summary>
/// <param name="Symbol">Upper-case ticker, e.g. <c>BTC</c>.</param>
/// <param name="Change1DPercent">Change against the price 24 hours ago, in percent; null when unknown.</param>
/// <param name="At">When the exchange produced this price.</param>
public sealed record PriceTick(string Symbol, decimal PriceEur, decimal? Change1DPercent, DateTimeOffset At);
