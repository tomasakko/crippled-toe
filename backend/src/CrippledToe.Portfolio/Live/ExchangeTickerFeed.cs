using CrippledToe.Portfolio.Bitvavo;
using CrippledToe.Portfolio.Exchanges;

namespace CrippledToe.Portfolio.Live;

/// <summary>Live prices from Bitvavo, and from Kraken for the coins Bitvavo doesn't sell.</summary>
internal sealed class ExchangeTickerFeed(BitvavoTickerFeed bitvavo, KrakenTickerFeed kraken, BitvavoPriceSource bitvavoMarkets, TimeProvider clock)
    : ITickerFeed
{
    private const string Watcher = "feed";
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(1);

    public Task RunAsync(WatchList watchList, Func<PriceTick, ValueTask> onTick, CancellationToken ct)
    {
        var onBitvavo = new WatchList();
        var onKraken = new WatchList();
        return Task.WhenAll(
            bitvavo.RunAsync(onBitvavo, onTick, ct),
            kraken.RunAsync(onKraken, onTick, ct),
            SplitAsync(watchList, onBitvavo, onKraken, ct));
    }

    private async Task SplitAsync(WatchList watchList, WatchList onBitvavo, WatchList onKraken, CancellationToken ct)
    {
        while (true)
        {
            var changed = watchList.WaitForChangeAsync(ct);
            var (elsewhere, isCertain) = await FindUnlistedAsync(watchList.Symbols, ct).ConfigureAwait(false);
            onBitvavo.Set(Watcher, watchList.Symbols.Except(elsewhere).ToHashSet(StringComparer.Ordinal));
            onKraken.Set(Watcher, elsewhere);
            await (isCertain ? changed : Task.WhenAny(changed, Task.Delay(RetryDelay, clock, ct))).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
        }
    }

    /// <summary>The coins Bitvavo doesn't sell; uncertain when its market list can't be read.</summary>
    private async Task<(HashSet<string> Symbols, bool IsCertain)> FindUnlistedAsync(IReadOnlySet<string> symbols, CancellationToken ct)
    {
        var unlisted = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            foreach (var symbol in symbols)
            {
                if (!await bitvavoMarkets.IsListedAsync(symbol, ct).ConfigureAwait(false)) unlisted.Add(symbol);
            }
            return (unlisted, true);
        }
        catch (ExchangeException)
        {
            return ([], false);
        }
    }
}
