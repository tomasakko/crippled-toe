namespace CrippledToe.Portfolio.Exchanges;

/// <summary>One buy of a coin with euros, fees included.</summary>
public sealed record ExchangeBuy(string Symbol, decimal SpentEur, DateTimeOffset At);
