using CrippledToe.Portfolio.Exchanges;

namespace CrippledToe.Portfolio.Years;

/// <summary>One calendar year: every trade, the totals per coin, and the wallet at both ends.</summary>
/// <param name="Trades">Newest first.</param>
/// <param name="Coins">Most euros traded first.</param>
/// <param name="Start">The first saved day of the year; null when the app wasn't saving yet.</param>
/// <param name="End">1 January of the next year, or the last saved day before it.</param>
/// <param name="Warnings">Which trades are missing and why.</param>
public sealed record WalletYear(
    int Year,
    IReadOnlyList<ExchangeTrade> Trades,
    IReadOnlyList<CoinYear> Coins,
    WalletDay? Start,
    WalletDay? End,
    IReadOnlyList<string> Warnings)
{
    public decimal SpentEur => Coins.Sum(c => c.SpentEur);

    public decimal ReceivedEur => Coins.Sum(c => c.ReceivedEur);

    /// <summary>Only the fees the exchanges list.</summary>
    public decimal FeesEur => Trades.Sum(t => t.FeeEur ?? 0);
}

/// <summary>What was traded in one coin; euros include the fees.</summary>
public sealed record CoinYear(string Symbol, decimal BoughtAmount, decimal SpentEur, decimal SoldAmount, decimal ReceivedEur)
{
    /// <summary>Null when nothing was bought.</summary>
    public decimal? AverageBuyPriceEur => BoughtAmount > 0 ? SpentEur / BoughtAmount : null;
}
