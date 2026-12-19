using System.Collections.Concurrent;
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
}

internal sealed partial class CoinNewsService(
    INewsReader reader,
    ICoinSummarizer summarizer,
    IOptions<TakeOptions> options,
    TimeProvider clock,
    ILogger<CoinNewsService> logger) : ICoinNews
{
    private const int MaxCachedCoins = 100;
    private static readonly TimeSpan ErrorRetryAfter = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, CachedNews> _news = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, CachedTake> _takes = new(StringComparer.Ordinal);

    public async Task<CoinNews> GetAsync(string symbol, CancellationToken ct = default)
    {
        if (!KnownCoins.IsTicker(symbol)) throw new ArgumentException($"'{symbol}' is not a coin ticker.", nameof(symbol));
        var coin = KnownCoins.Find(symbol);
        var now = clock.GetUtcNow();

        // A load that failed after its caller gave up stays cached; never serve that.
        if (_news.TryGetValue(coin.Symbol, out var cached) && cached.ExpiresAt > now && !cached.Load.IsFaulted)
        {
            return await cached.Load.WaitAsync(ct).ConfigureAwait(false);
        }

        // Callers share one load, so it must not stop when one of them gives up.
        var entry = new CachedNews(LoadAsync(coin), now + options.Value.NewsCacheDuration);
        _news[coin.Symbol] = entry;
        DropExpired(now);
        try
        {
            var news = await entry.Load.WaitAsync(ct).ConfigureAwait(false);
            if (news.Take.State == TakeState.Error) _news.TryUpdate(coin.Symbol, entry with { ExpiresAt = now + ErrorRetryAfter }, entry);
            return news;
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            _news.TryRemove(new KeyValuePair<string, CachedNews>(coin.Symbol, entry));
            throw;
        }
    }

    private async Task<CoinNews> LoadAsync(Coin coin)
    {
        var read = await reader.ReadAsync([coin]).ConfigureAwait(false);
        var articles = read.ByCoin.GetValueOrDefault(coin.Symbol) ?? [];
        return new CoinNews(coin.Symbol, coin.Name, read.FetchedAt, articles, await TakeAsync(coin, articles).ConfigureAwait(false));
    }

    private async Task<TakeResult> TakeAsync(Coin coin, IReadOnlyList<NewsArticle> articles)
    {
        if (articles.Count == 0) return new TakeResult(TakeState.NoNews);
        if (!summarizer.IsConfigured) return new TakeResult(TakeState.NotConfigured);

        // Same articles as last time: reuse the take instead of paying for it again.
        var fingerprint = string.Join('\n', articles.Select(a => a.Url.AbsoluteUri));
        if (_takes.TryGetValue(coin.Symbol, out var previous) && previous.Fingerprint == fingerprint)
        {
            return new TakeResult(TakeState.Ready, previous.Take);
        }

        try
        {
            var take = await summarizer.SummarizeAsync(coin, articles).ConfigureAwait(false);
            _takes[coin.Symbol] = new CachedTake(fingerprint, take);
            return new TakeResult(TakeState.Ready, take);
        }
        catch (SummarizerException ex)
        {
            LogTakeFailed(logger, coin.Symbol, ex);
            return new TakeResult(TakeState.Error, Error: ex.Message);
        }
    }

    private void DropExpired(DateTimeOffset now)
    {
        if (_news.Count <= MaxCachedCoins) return;
        foreach (var (symbol, entry) in _news)
        {
            if (entry.ExpiresAt > now) continue;
            _news.TryRemove(symbol, out _);
            _takes.TryRemove(symbol, out _);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "No take for {Symbol}")]
    private static partial void LogTakeFailed(ILogger logger, string symbol, Exception exception);

    private sealed record CachedNews(Task<CoinNews> Load, DateTimeOffset ExpiresAt);

    private sealed record CachedTake(string Fingerprint, CoinTake Take);
}
