using System.Collections.Concurrent;
using CrippledToe.News.Archive;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CrippledToe.News.Takes;

public enum TakeState
{
    Ready,
    NotConfigured,
    NoNews,
    Error,
}

/// <summary>The take on a coin's news, or why there is none.</summary>
public sealed record TakeResult(TakeState State, CoinTake? Take = null, string? Error = null);

/// <summary>A coin's recent articles, newest first, with the LLM's take on them.</summary>
public sealed record CoinNews(string Symbol, string Name, DateTimeOffset FetchedAt, IReadOnlyList<NewsArticle> Articles, TakeResult Take);

/// <summary>News plus take per coin, cached so repeat views don't re-read the feeds or re-ask the LLM.</summary>
public interface ICoinNews
{
    /// <exception cref="ArgumentException"><paramref name="symbol"/> is not a coin ticker.</exception>
    Task<CoinNews> GetAsync(string symbol, CancellationToken ct = default);

    /// <summary>Reads the coin's news now, however fresh the cached news is. For the background refresh.</summary>
    /// <exception cref="ArgumentException"><paramref name="symbol"/> is not a coin ticker.</exception>
    Task<CoinNews> RefreshAsync(string symbol, CancellationToken ct = default);
}

internal sealed partial class CoinNewsService(
    INewsReader reader,
    ICoinSummarizer summarizer,
    INewsArchive archive,
    IOptions<TakeOptions> options,
    TimeProvider clock,
    ILogger<CoinNewsService> logger) : ICoinNews
{
    private const int MaxCachedCoins = 100;
    private static readonly TimeSpan ErrorRetryAfter = TimeSpan.FromMinutes(1);

    private readonly Lock _loadGate = new();
    private readonly ConcurrentDictionary<string, CachedNews> _news = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, StoredTake> _takes = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Task> _restored = new(StringComparer.Ordinal);

    public async Task<CoinNews> GetAsync(string symbol, CancellationToken ct = default)
    {
        var coin = Find(symbol);
        await RestoreOnceAsync(coin, ct).ConfigureAwait(false);

        return await CachedOrNew(coin, IsFresh).WaitAsync(ct).ConfigureAwait(false);
    }

    public async Task<CoinNews> RefreshAsync(string symbol, CancellationToken ct = default)
    {
        var coin = Find(symbol);
        await RestoreOnceAsync(coin, ct).ConfigureAwait(false);

        // Join a read that is already under way instead of reading the feeds twice.
        return await CachedOrNew(coin, cached => !cached.Load.IsCompleted).WaitAsync(ct).ConfigureAwait(false);
    }

    private static Coin Find(string symbol) =>
        KnownCoins.IsTicker(symbol) ? KnownCoins.Find(symbol) : throw new ArgumentException($"'{symbol}' is not a coin ticker.", nameof(symbol));

    /// <summary>
    /// Callers share one load, so it doesn't stop when one of them gives up. Checked and started under one lock,
    /// because two loads at once would pay for two takes.
    /// </summary>
    private Task<CoinNews> CachedOrNew(Coin coin, Func<CachedNews, bool> canUse)
    {
        lock (_loadGate)
        {
            if (_news.TryGetValue(coin.Symbol, out var cached) && canUse(cached)) return cached.Load;
            var load = ReadAsync(coin);
            _news[coin.Symbol] = new CachedNews(load, clock.GetUtcNow());
            DropStale();
            return load;
        }
    }

    private bool IsFresh(CachedNews cached) => cached.LoadedAt + KeepFor(cached.Load) > clock.GetUtcNow();

    private TimeSpan KeepFor(Task<CoinNews> load)
    {
        if (!load.IsCompleted) return options.Value.NewsCacheDuration;
        if (!load.IsCompletedSuccessfully) return TimeSpan.Zero;
        return load.Result.Take.State switch
        {
            TakeState.Error => ErrorRetryAfter,
            // Saved before the key was added: read again to get a take.
            TakeState.NotConfigured when summarizer.IsConfigured => TimeSpan.Zero,
            _ => options.Value.NewsCacheDuration,
        };
    }

    private async Task<CoinNews> ReadAsync(Coin coin)
    {
        var read = await reader.ReadAsync([coin]).ConfigureAwait(false);
        var articles = read.ByCoin.GetValueOrDefault(coin.Symbol) ?? [];
        var (take, isNew) = await TakeAsync(coin, articles).ConfigureAwait(false);
        var news = new CoinNews(coin.Symbol, coin.Name, read.FetchedAt, articles, take);
        await SaveAsync(news, isNew).ConfigureAwait(false);
        return news;
    }

    private async Task<(TakeResult Take, bool IsNew)> TakeAsync(Coin coin, IReadOnlyList<NewsArticle> articles)
    {
        if (articles.Count == 0) return (new TakeResult(TakeState.NoNews), false);
        if (!summarizer.IsConfigured) return (new TakeResult(TakeState.NotConfigured), false);

        // Same articles, or a take still young enough: reuse it instead of paying for a new one.
        if (_takes.TryGetValue(coin.Symbol, out var previous)
            && (previous.IsFor(articles) || previous.Take.MadeAt + options.Value.TakeRefreshAfter > clock.GetUtcNow()))
        {
            return (new TakeResult(TakeState.Ready, previous.RenumberedFor(articles)), false);
        }

        try
        {
            var take = await summarizer.SummarizeAsync(coin, articles).ConfigureAwait(false);
            _takes[coin.Symbol] = new StoredTake(take, [.. articles.Select(a => a.Url)]);
            return (new TakeResult(TakeState.Ready, take), true);
        }
        catch (SummarizerException ex)
        {
            LogTakeFailed(logger, coin.Symbol, ex);
            return (new TakeResult(TakeState.Error, Error: ex.Message), false);
        }
    }

    /// <summary>Saving is a bonus: news that can't be saved is still shown.</summary>
    private async Task SaveAsync(CoinNews news, bool newTake)
    {
        try
        {
            var take = news.Take.State == TakeState.Ready ? _takes.GetValueOrDefault(news.Symbol) : null;
            await archive.SaveAsync(news, take, newTake).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogArchiveFailed(logger, "save", news.Symbol, ex);
        }
    }

    /// <summary>After a restart, picks up the coin's saved news and take, once per coin.</summary>
    private Task RestoreOnceAsync(Coin coin, CancellationToken ct) =>
        _restored.GetOrAdd(coin.Symbol, _ => RestoreAsync(coin)).WaitAsync(ct);

    private async Task RestoreAsync(Coin coin)
    {
        try
        {
            if (await archive.LatestAsync(coin).ConfigureAwait(false) is not { } saved) return;
            if (saved.Take is not null) _takes.TryAdd(coin.Symbol, saved.Take);
            _news.TryAdd(coin.Symbol, new CachedNews(Task.FromResult(saved.News), saved.News.FetchedAt));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogArchiveFailed(logger, "read", coin.Symbol, ex);
        }
    }

    private void DropStale()
    {
        if (_news.Count <= MaxCachedCoins) return;
        foreach (var (symbol, entry) in _news)
        {
            if (IsFresh(entry)) continue;
            _news.TryRemove(symbol, out _);
            _takes.TryRemove(symbol, out _);
            _restored.TryRemove(symbol, out _);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "No take for {Symbol}")]
    private static partial void LogTakeFailed(ILogger logger, string symbol, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not {Action} the saved news for {Symbol}")]
    private static partial void LogArchiveFailed(ILogger logger, string action, string symbol, Exception exception);

    private sealed record CachedNews(Task<CoinNews> Load, DateTimeOffset LoadedAt);
}
