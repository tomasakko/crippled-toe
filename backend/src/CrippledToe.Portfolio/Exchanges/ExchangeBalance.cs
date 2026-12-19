namespace CrippledToe.Portfolio.Exchanges;

/// <summary>How much of one asset a source holds, split by what the user can do with it.</summary>
/// <param name="Symbol">Upper-case ticker, e.g. <c>BTC</c>, or <c>EUR</c> for cash.</param>
/// <param name="Available">Free to trade or withdraw.</param>
/// <param name="InOrder">Reserved for open orders.</param>
/// <param name="Staked">Locked in staking.</param>
public sealed record ExchangeBalance(string Symbol, decimal Available, decimal InOrder = 0, decimal Staked = 0)
{
    public decimal Total => Available + InOrder + Staked;
}
