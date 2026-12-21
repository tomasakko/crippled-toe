using CrippledToe.News.Takes;
using CrippledToe.Portfolio;
using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CrippledToe.Picks;

/// <summary>
/// Reads the news of the coins picks look at (yours plus the well-known ones) every <see cref="NewsRefreshOptions.Interval"/>,
/// so opening a coin or the picks shows fresh news at once. One coin at a time, as Google News refuses bursts.
/// </summary>
internal sealed partial class NewsRefresher(
    ICoinNews news,
    IPortfolioService portfolio,
    IOptions<NewsRefreshOptions> options,
    TimeProvider clock,
    ILogger<NewsRefresher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var o = options.Value;
        if (!o.Enabled) return;
        try
        {
            await Task.Delay(o.FirstRunAfter, clock, stoppingToken).ConfigureAwait(false);
            using var timer = new PeriodicTimer(o.Interval, clock);
            do
            {
                await TryRefreshAllAsync(stoppingToken).ConfigureAwait(false);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    /// <summary>A failed round is logged and the next one tries again; it must never stop the backend.</summary>
    private async Task TryRefreshAllAsync(CancellationToken ct)
    {
        try
        {
            await RefreshAllAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogRoundFailed(logger, ex);
        }
    }

    internal async Task RefreshAllAsync(CancellationToken ct)
    {
        var symbols = PicksService.CoinsToRead(await HeldAsync(ct).ConfigureAwait(false));
        var failed = 0;
        foreach (var symbol in symbols)
        {
            try
            {
                await news.RefreshAsync(symbol, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failed++;
                LogCoinFailed(logger, symbol, ex);
            }
        }
        LogRefreshed(logger, symbols.Count - failed, symbols.Count);
    }

    /// <summary>The coins in the wallet; none when the exchange can't be read, so the well-known ones still refresh.</summary>
    private async Task<IEnumerable<string>> HeldAsync(CancellationToken ct)
    {
        try
        {
            var snapshot = await portfolio.GetPortfolioAsync(ct).ConfigureAwait(false);
            return snapshot.Holdings.Where(h => h.Amount > 0).Select(h => h.Symbol);
        }
        catch (ExchangeException)
        {
            return [];
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "News refreshed for {Done} of {Total} coins")]
    private static partial void LogRefreshed(ILogger logger, int done, int total);

    [LoggerMessage(Level = LogLevel.Warning, Message = "News refresh round failed")]
    private static partial void LogRoundFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "News refresh failed for {Symbol}")]
    private static partial void LogCoinFailed(ILogger logger, string symbol, Exception exception);
}
