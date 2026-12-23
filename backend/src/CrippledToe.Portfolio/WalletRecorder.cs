using CrippledToe.Core;
using CrippledToe.Portfolio.Demo;
using Microsoft.Extensions.Logging;

namespace CrippledToe.Portfolio;

/// <summary>Saves the wallet once a day, as soon as every exchange answered.</summary>
internal sealed partial class WalletRecorder(
    IPortfolioService portfolio,
    IWalletHistory history,
    TimeProvider clock,
    ILogger<WalletRecorder> logger) : PeriodicJob(FirstRunAfter, CheckEvery, clock, logger)
{
    private static readonly TimeSpan FirstRunAfter = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan CheckEvery = TimeSpan.FromMinutes(10);

    /// <summary>From noon a coin without a price is taken as gone from the exchanges, so the day is saved without it.</summary>
    private const int GiveUpOnPricesHour = 12;

    public override async Task RunOnceAsync(CancellationToken ct)
    {
        var now = Clock.GetLocalNow();
        var today = DateOnly.FromDateTime(now.DateTime);
        if (history.Has(today)) return;

        var snapshot = await portfolio.GetPortfolioAsync(ct).ConfigureAwait(false);
        if (!IsComplete(snapshot) || (now.Hour < GiveUpOnPricesHour && HasLostAPrice(snapshot))) return;

        history.Add(new WalletDay(
            today,
            now,
            snapshot.TotalEur,
            snapshot.CashEur,
            [.. snapshot.Holdings.Select(h => new WalletDayCoin(h.Symbol, h.Amount, h.PriceEur, h.ValueEur))],
            [.. Connected(snapshot).Select(e => e.Id)]));
        LogSaved(logger, today);
    }

    /// <summary>A missing exchange or missing prices would look like a crash; the demo wallet isn't the user's money.</summary>
    private static bool IsComplete(PortfolioSnapshot snapshot) =>
        Connected(snapshot).Any()
        && !snapshot.Exchanges.Any(e => e.State == ExchangeState.Error || e.Id == DemoWalletConnector.ExchangeId)
        && (snapshot.Holdings.Count == 0 || snapshot.Holdings.Any(h => h.PriceEur is not null));

    /// <summary>A coin that had a price on the last saved day and has none now: most likely the exchange didn't answer.</summary>
    private bool HasLostAPrice(PortfolioSnapshot snapshot)
    {
        if (history.All() is not [.., var lastDay]) return false;
        var priced = lastDay.Coins.Where(c => c.PriceEur is not null).Select(c => c.Symbol).ToHashSet(StringComparer.Ordinal);
        return snapshot.Holdings.Any(h => h.PriceEur is null && priced.Contains(h.Symbol));
    }

    private static IEnumerable<ExchangeStatusDto> Connected(PortfolioSnapshot snapshot) =>
        snapshot.Exchanges.Where(e => e.State == ExchangeState.Connected);

    [LoggerMessage(Level = LogLevel.Information, Message = "Saved the wallet of {Day}")]
    private static partial void LogSaved(ILogger logger, DateOnly day);
}
