using CrippledToe.Core;
using System.Collections.Concurrent;
using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace CrippledToe.Portfolio.Live;

/// <summary>Live prices for the coins the app is watching.</summary>
public interface ILivePrices
{
    /// <summary>
    /// Replaces what <paramref name="watcherId"/> watches. Returns the tickers in upper case and the latest
    /// known price of each. Throws <see cref="ArgumentException"/> for an invalid ticker or too many of them.
    /// </summary>
    WatchResult Watch(string watcherId, IReadOnlyCollection<string> symbols);

    void Unwatch(string watcherId);

    /// <summary>The latest known price of a watched coin, or null when none has arrived yet.</summary>
    PriceTick? Latest(string symbol);

    /// <summary>Every price change, for the one reader that broadcasts them.</summary>
    ChannelReader<PriceTick> Changes { get; }
}

/// <param name="Symbols">The watched tickers, upper case.</param>
/// <param name="Latest">The latest known price of each, where there is one yet.</param>
public sealed record WatchResult(IReadOnlySet<string> Symbols, IReadOnlyList<PriceTick> Latest);

/// <summary>Runs the ticker feed while anyone is watching and keeps the latest price per coin.</summary>
internal sealed class LivePriceService(ITickerFeed feed, IOptions<LivePriceOptions> options) : BackgroundService, ILivePrices
{
    // Prices arrive about once a second per coin; if the broadcaster falls behind, only the newest matter.
    private const int ChangeBufferSize = 1_000;

    private readonly WatchList _watchList = new();
    private readonly ConcurrentDictionary<string, PriceTick> _latest = new(StringComparer.Ordinal);
    private readonly Channel<PriceTick> _changes = Channel.CreateBounded<PriceTick>(
        new BoundedChannelOptions(ChangeBufferSize) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    public ChannelReader<PriceTick> Changes => _changes.Reader;

    public WatchResult Watch(string watcherId, IReadOnlyCollection<string> symbols)
    {
        var max = options.Value.MaxSymbolsPerWatcher;
        if (symbols.Count > max) throw new ArgumentException($"Watch at most {max} coins at once.", nameof(symbols));
        var normalized = new HashSet<string>(StringComparer.Ordinal);
        foreach (var symbol in symbols)
        {
            if (!Ticker.TryNormalize(symbol, out var upper)) throw new ArgumentException($"'{symbol}' is not a coin ticker.", nameof(symbols));
            normalized.Add(upper);
        }

        _watchList.Set(watcherId, normalized);
        ForgetUnwatched();
        return new WatchResult(normalized, [.. normalized.Select(s => _latest.GetValueOrDefault(s)).OfType<PriceTick>()]);
    }

    public void Unwatch(string watcherId)
    {
        _watchList.Remove(watcherId);
        ForgetUnwatched();
    }

    public PriceTick? Latest(string symbol) => _latest.GetValueOrDefault(symbol);

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => feed.RunAsync(_watchList, OnTickAsync, stoppingToken);

    /// <summary>An unwatched coin's price goes stale, and a stale price could fire an alert later.</summary>
    private void ForgetUnwatched()
    {
        var watched = _watchList.Symbols;
        foreach (var symbol in _latest.Keys)
        {
            if (!watched.Contains(symbol)) _latest.TryRemove(symbol, out _);
        }
    }

    private ValueTask OnTickAsync(PriceTick tick)
    {
        if (!_watchList.Symbols.Contains(tick.Symbol)) return ValueTask.CompletedTask;
        if (_latest.TryGetValue(tick.Symbol, out var previous) && previous.PriceEur == tick.PriceEur) return ValueTask.CompletedTask;
        _latest[tick.Symbol] = tick;
        _changes.Writer.TryWrite(tick);
        return ValueTask.CompletedTask;
    }
}
