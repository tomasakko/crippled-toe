namespace CrippledToe.Portfolio.Exchanges;

public enum TradeSide
{
    Buy,
    Sell,
}

/// <summary>One coin bought or sold for euros.</summary>
/// <param name="TotalEur">What left the account for a buy, or came in for a sale: fees are already in it.</param>
/// <param name="FeeEur">Null when the exchange doesn't list the fee.</param>
/// <param name="Exchange">Name of the exchange, filled in by the portfolio service.</param>
public sealed record ExchangeTrade(
    TradeSide Side,
    string Symbol,
    decimal Amount,
    decimal TotalEur,
    decimal? FeeEur,
    DateTimeOffset At,
    string Exchange = "");

/// <param name="IsComplete">False when there were more trades than one read may fetch; the oldest are missing.</param>
public sealed record ExchangeTrades(IReadOnlyList<ExchangeTrade> Trades, bool IsComplete)
{
    public static readonly ExchangeTrades None = new([], IsComplete: true);
}
