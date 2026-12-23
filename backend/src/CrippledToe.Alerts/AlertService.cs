using CrippledToe.Portfolio.Exchanges;
using CrippledToe.Core;
using CrippledToe.Core.Storage;

namespace CrippledToe.Alerts;

/// <summary>The user's price alerts.</summary>
public interface IAlertService
{
    IReadOnlyList<PriceAlert> List();

    /// <exception cref="AlertRequestException">Invalid coin or price, too many alerts, or the price is already past the target.</exception>
    Task<PriceAlert> CreateAsync(NewPriceAlert request, CancellationToken ct = default);

    /// <summary>Switches an alert on (re-arming a triggered one) or off. Null when there is no such alert.</summary>
    /// <exception cref="AlertRequestException">The price is still past the target, so the alert would fire again at once.</exception>
    Task<PriceAlert?> SwitchAsync(Guid id, bool enabled, CancellationToken ct = default);

    bool Delete(Guid id);

    /// <summary>Marks an alert as fired at <paramref name="priceEur"/> and switches it off. Null when it was no longer armed.</summary>
    PriceAlert? MarkTriggered(Guid id, decimal priceEur);
}

internal sealed class AlertService(IPriceSource prices, IValueStore store, TimeProvider clock) : IAlertService
{
    public const int MaxAlerts = 100;
    public const string StoreName = "alerts";

    private readonly IStoredValue<List<PriceAlert>> _alerts = store.Open<List<PriceAlert>>(StoreName, () => []);

    public IReadOnlyList<PriceAlert> List() => [.. _alerts.Read().OrderByDescending(a => a.CreatedAt)];

    public async Task<PriceAlert> CreateAsync(NewPriceAlert request, CancellationToken ct = default)
    {
        if (!Ticker.TryNormalize(request.Symbol, out var symbol)) throw new AlertRequestException($"'{request.Symbol}' is not a coin ticker.");
        if (request.TargetEur <= 0) throw new AlertRequestException("The price must be more than €0.");
        if (_alerts.Read().Count >= MaxAlerts) throw TooMany();

        var alert = new PriceAlert(Guid.NewGuid(), symbol, request.Direction, request.TargetEur, Enabled: true, clock.GetUtcNow());
        await RefuseWhenPassedAsync(alert, "Pick a price it hasn't reached yet.", ct).ConfigureAwait(false);

        // Checked again under the lock, in case another request added one meanwhile.
        _alerts.Update(all => all.Count >= MaxAlerts ? throw TooMany() : [.. all, alert]);
        return alert;
    }

    public async Task<PriceAlert?> SwitchAsync(Guid id, bool enabled, CancellationToken ct = default)
    {
        if (_alerts.Read().Find(a => a.Id == id) is not { } alert) return null;
        if (alert.Enabled == enabled) return alert;
        if (!enabled) return Change(id, a => a with { Enabled = false });

        await RefuseWhenPassedAsync(alert, "Switch it on again once the price has moved back.", ct).ConfigureAwait(false);
        return Change(id, a => a with { Enabled = true, TriggeredAt = null, TriggeredPriceEur = null });
    }

    public bool Delete(Guid id) => _alerts.Update(all =>
    {
        var kept = all.Where(a => a.Id != id).ToList();
        return (kept, kept.Count != all.Count);
    });

    public PriceAlert? MarkTriggered(Guid id, decimal priceEur)
    {
        var fired = false;
        var alert = Change(id, a =>
        {
            if (!a.Enabled) return a;
            fired = true;
            return a with { Enabled = false, TriggeredAt = clock.GetUtcNow(), TriggeredPriceEur = priceEur };
        });
        return fired ? alert : null;
    }

    private PriceAlert? Change(Guid id, Func<PriceAlert, PriceAlert> change) => _alerts.Update(all =>
    {
        var index = all.FindIndex(a => a.Id == id);
        if (index < 0) return (all, (PriceAlert?)null);
        var updated = change(all[index]);
        var copy = all.ToList();
        copy[index] = updated;
        return (copy, updated);
    });

    private async Task RefuseWhenPassedAsync(PriceAlert alert, string advice, CancellationToken ct)
    {
        if (await CurrentPriceAsync(alert.Symbol, ct).ConfigureAwait(false) is not { } price || !alert.IsMetBy(price)) return;
        var side = alert.Direction == AlertDirection.Above ? "above" : "below";
        throw new AlertRequestException(
            $"{alert.Symbol} is already {side} {EuroPrice.Format(alert.TargetEur)} (now {EuroPrice.Format(price)}). {advice}");
    }

    private async Task<decimal?> CurrentPriceAsync(string symbol, CancellationToken ct)
    {
        try
        {
            var quotes = await prices.GetQuotesAsync([symbol], ct).ConfigureAwait(false);
            if (quotes.TryGetValue(symbol, out var quote)) return quote.PriceEur;
        }
        catch (ExchangeException)
        {
            // Prices are only a sanity check here; without them the alert is still worth saving.
            return null;
        }
        throw new AlertRequestException($"Neither Bitvavo nor Kraken has a euro market for {symbol}, so there is no price to watch.");
    }

    private static AlertRequestException TooMany() => new($"You can have at most {MaxAlerts} alerts. Delete one first.");
}
