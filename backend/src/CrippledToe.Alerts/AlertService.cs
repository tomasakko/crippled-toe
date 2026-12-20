using CrippledToe.Portfolio.Exchanges;
using CrippledToe.Core;
using Microsoft.Extensions.Options;

namespace CrippledToe.Alerts;

/// <summary>The user's price alerts.</summary>
public interface IAlertService
{
    IReadOnlyList<PriceAlert> List();

    /// <exception cref="AlertRequestException">Invalid coin or price, too many alerts, or the price is already past the target.</exception>
    Task<PriceAlert> CreateAsync(NewPriceAlert request, CancellationToken ct = default);

    /// <summary>Switches an alert on (re-arming a triggered one) or off. Null when there is no such alert.</summary>
    PriceAlert? Switch(Guid id, bool enabled);

    bool Delete(Guid id);

    /// <summary>Marks an alert as fired at <paramref name="priceEur"/> and switches it off. Null when it was no longer armed.</summary>
    PriceAlert? MarkTriggered(Guid id, decimal priceEur);
}

internal sealed class AlertService(IPriceSource prices, IOptions<StorageOptions> storage, TimeProvider clock) : IAlertService
{
    public const int MaxAlerts = 100;
    public const string FileName = "alerts.json";

    private readonly JsonFile<List<PriceAlert>> _file = new(storage.Value.PathFor(FileName), () => []);

    public IReadOnlyList<PriceAlert> List() => [.. _file.Read().OrderByDescending(a => a.CreatedAt)];

    public async Task<PriceAlert> CreateAsync(NewPriceAlert request, CancellationToken ct = default)
    {
        if (!Ticker.TryNormalize(request.Symbol, out var symbol)) throw new AlertRequestException($"'{request.Symbol}' is not a coin ticker.");
        if (request.TargetEur <= 0) throw new AlertRequestException("The price must be more than €0.");
        if (_file.Read().Count >= MaxAlerts) throw TooMany();

        var now = await CurrentPriceAsync(symbol, ct).ConfigureAwait(false);
        var alert = new PriceAlert(Guid.NewGuid(), symbol, request.Direction, request.TargetEur, Enabled: true, clock.GetUtcNow());
        if (now is { } price && alert.IsMetBy(price))
        {
            var side = request.Direction == AlertDirection.Above ? "above" : "below";
            throw new AlertRequestException($"{symbol} is already {side} €{request.TargetEur} (now €{price}). Pick a price it hasn't reached yet.");
        }

        // Checked again under the file's lock, in case another request added one meanwhile.
        _file.Update(all => all.Count >= MaxAlerts ? throw TooMany() : [.. all, alert]);
        return alert;
    }

    public PriceAlert? Switch(Guid id, bool enabled) =>
        Change(id, a => a.Enabled == enabled ? a : enabled ? a with { Enabled = true, TriggeredAt = null, TriggeredPriceEur = null } : a with { Enabled = false });

    public bool Delete(Guid id) => _file.Update(all =>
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

    private PriceAlert? Change(Guid id, Func<PriceAlert, PriceAlert> change) => _file.Update(all =>
    {
        var index = all.FindIndex(a => a.Id == id);
        if (index < 0) return (all, (PriceAlert?)null);
        var updated = change(all[index]);
        var copy = all.ToList();
        copy[index] = updated;
        return (copy, updated);
    });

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
        throw new AlertRequestException($"Bitvavo has no euro market for {symbol}, so there is no price to watch.");
    }

    private static AlertRequestException TooMany() => new($"You can have at most {MaxAlerts} alerts. Delete one first.");
}
