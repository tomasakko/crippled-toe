using CrippledToe.Alerts;
using CrippledToe.Portfolio.Live;
using Microsoft.AspNetCore.SignalR;

namespace CrippledToe.Api;

/// <summary>What the price hub calls on the app.</summary>
public interface IPriceClient
{
    Task PriceChanged(PriceTick tick);

    /// <summary>A price alert fired; sent to every connection.</summary>
    Task AlertTriggered(PriceAlert alert);
}

/// <summary>
/// Live prices over SignalR at <c>/hubs/prices</c>. The app calls <c>Watch(["BTC", "ETH"])</c> with the coins on
/// screen, gets their latest prices back, then receives <c>PriceChanged</c> for each update.
/// </summary>
internal sealed class PriceHub(ILivePrices prices) : Hub<IPriceClient>
{
    public const string Path = "/hubs/prices";

    private const string WatchedKey = "watched";

    public static string GroupFor(string symbol) => "price:" + symbol;

    public async Task<IReadOnlyList<PriceTick>> Watch(string[] symbols)
    {
        WatchResult watch;
        try
        {
            watch = prices.Watch(Context.ConnectionId, symbols ?? []);
        }
        catch (ArgumentException ex)
        {
            throw new HubException(ex.Message);
        }

        var wanted = watch.Symbols;
        var before = Context.Items.TryGetValue(WatchedKey, out var value) && value is IReadOnlySet<string> set ? set : new HashSet<string>();
        foreach (var symbol in before.Except(wanted))
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupFor(symbol)).ConfigureAwait(false);
        }
        foreach (var symbol in wanted.Except(before))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(symbol)).ConfigureAwait(false);
        }
        Context.Items[WatchedKey] = wanted;
        return watch.Latest;
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        prices.Unwatch(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}

/// <summary>Sends every price change to the app connections watching that coin.</summary>
internal sealed class PriceBroadcaster(ILivePrices prices, IHubContext<PriceHub, IPriceClient> hub) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var tick in prices.Changes.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            await hub.Clients.Group(PriceHub.GroupFor(tick.Symbol)).PriceChanged(tick).ConfigureAwait(false);
        }
    }
}
