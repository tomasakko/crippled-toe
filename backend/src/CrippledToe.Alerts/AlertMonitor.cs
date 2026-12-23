using CrippledToe.Alerts.Push;
using CrippledToe.Portfolio.Live;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CrippledToe.Alerts;

/// <summary>Something that tells the user an alert fired: push to phones, the open app over SignalR, ...</summary>
public interface IAlertNotifier
{
    Task NotifyAsync(PriceAlert alert, CancellationToken ct);
}

/// <summary>Alert settings, bound from <c>Alerts</c>.</summary>
public sealed class AlertOptions
{
    public const string SectionName = "Alerts";

    /// <summary>How often armed alerts are checked against the latest live prices.</summary>
    public TimeSpan CheckInterval { get; set; } = TimeSpan.FromSeconds(5);
}

/// <summary>
/// Keeps the live price feed subscribed to every coin with an armed alert and fires an alert the first time its
/// coin's price crosses the target.
/// </summary>
internal sealed partial class AlertMonitor(
    IAlertService alerts,
    ILivePrices prices,
    IEnumerable<IAlertNotifier> notifiers,
    IOptions<AlertOptions> options,
    ILogger<AlertMonitor> logger) : BackgroundService
{
    public const string WatcherId = "alerts";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.CheckInterval);
        try
        {
            do
            {
                await TryCheckAsync(stoppingToken).ConfigureAwait(false);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
        finally
        {
            prices.Unwatch(WatcherId);
        }
    }

    /// <summary>A failed pass (e.g. storage is down) is logged and the next one tries again; it must never stop the backend.</summary>
    internal async Task TryCheckAsync(CancellationToken ct)
    {
        try
        {
            await CheckAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            LogCheckFailed(logger, ex);
        }
    }

    /// <summary>One pass: watch the armed coins, fire what crossed. Internal so tests can step it.</summary>
    internal async Task CheckAsync(CancellationToken ct)
    {
        var armed = alerts.List().Where(a => a.Enabled).ToList();
        prices.Watch(WatcherId, [.. armed.Select(a => a.Symbol).Distinct()]);

        foreach (var alert in armed)
        {
            if (prices.Latest(alert.Symbol) is not { } tick || !alert.IsMetBy(tick.PriceEur)) continue;
            if (alerts.MarkTriggered(alert.Id, tick.PriceEur) is not { } fired) continue;

            LogFired(logger, fired.Symbol, fired.Direction, fired.TargetEur, tick.PriceEur);
            foreach (var notifier in notifiers)
            {
                try
                {
                    await notifier.NotifyAsync(fired, ct).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    // One broken channel (e.g. FCM down) must not stop the others or the monitor.
                    LogNotifyFailed(logger, ex, notifier.GetType().Name);
                }
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Alert fired: {Symbol} {Direction} {Target} at {Price}.")]
    private static partial void LogFired(ILogger logger, string symbol, AlertDirection direction, decimal target, decimal price);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Checking the price alerts failed; trying again on the next pass.")]
    private static partial void LogCheckFailed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not send an alert through {Notifier}.")]
    private static partial void LogNotifyFailed(ILogger logger, Exception ex, string notifier);
}

/// <summary>Sends a fired alert to the user's phones and web apps, through every push channel at once.</summary>
internal sealed class PushAlertNotifier(IEnumerable<IPushSender> senders) : IAlertNotifier
{
    public Task NotifyAsync(PriceAlert alert, CancellationToken ct)
    {
        var price = alert.TriggeredPriceEur ?? alert.TargetEur;
        var side = alert.Direction == AlertDirection.Above ? "above" : "below";
        var message = new PushMessage(
            $"{alert.Symbol} is {side} {EuroPrice.Format(alert.TargetEur)}",
            $"{alert.Symbol} is now {EuroPrice.Format(price)}. This alert is now off; you can switch it on again once the price has moved back.",
            new Dictionary<string, string> { ["alertId"] = alert.Id.ToString(), ["symbol"] = alert.Symbol });
        // Side by side, so one that fails doesn't keep the others from sending.
        return Task.WhenAll(senders.Select(sender => sender.SendAsync(message, ct)));
    }
}
