using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CrippledToe.Core;

/// <summary>Background work on a fixed rhythm. A failed run is logged and tried again next time; it never stops the backend.</summary>
public abstract partial class PeriodicJob(TimeSpan firstRunAfter, TimeSpan interval, TimeProvider clock, ILogger logger)
    : BackgroundService
{
    protected TimeProvider Clock { get; } = clock;

    protected virtual bool IsEnabled => true;

    protected sealed override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!IsEnabled) return;
        try
        {
            await Task.Delay(firstRunAfter, Clock, stoppingToken).ConfigureAwait(false);
            using var timer = new PeriodicTimer(interval, Clock);
            do
            {
                await TryRunAsync(stoppingToken).ConfigureAwait(false);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    public abstract Task RunOnceAsync(CancellationToken ct);

    private async Task TryRunAsync(CancellationToken ct)
    {
        try
        {
            await RunOnceAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested) // a timeout is a cancellation too, but not ours
        {
            LogRunFailed(logger, GetType().Name, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Job} failed; it tries again next time")]
    private static partial void LogRunFailed(ILogger logger, string job, Exception exception);
}
