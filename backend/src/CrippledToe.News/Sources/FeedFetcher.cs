using System.Collections.Concurrent;
using System.Net;
using CrippledToe.News.Parsing;
using Microsoft.Extensions.Options;

namespace CrippledToe.News.Sources;

/// <summary>Downloads and parses one feed. Named HttpClient: <see cref="ClientName"/>.</summary>
internal sealed class FeedFetcher(IHttpClientFactory httpClientFactory, IOptions<NewsReaderOptions> options, TimeProvider clock)
{
    public const string ClientName = "CrippledToe.News";

    private static readonly TimeSpan MaxRetryWait = TimeSpan.FromSeconds(30);

    /// <summary>Real feeds are well under 1 MB; anything far bigger is broken or hostile.</summary>
    internal const long MaxFeedBytes = 5 * 1024 * 1024;

    private readonly ConcurrentDictionary<string, CachedFeed> _cache = new(StringComparer.Ordinal);

    /// <summary>
    /// The feed's items, shared for <see cref="NewsReaderOptions.FeedCacheDuration"/>: reading news for several coins
    /// would otherwise download every publisher feed once per coin.
    /// </summary>
    public Task<IReadOnlyList<FeedItem>> FetchAsync(string url, CancellationToken ct) =>
        FetchAsync(url, FeedParser.ParseAsync, ct);

    /// <summary>Same, for a source whose answer isn't RSS or Atom, e.g. a JSON search API.</summary>
    public async Task<IReadOnlyList<FeedItem>> FetchAsync(string url, ItemParser parse, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (!_cache.TryGetValue(url, out var cached) || cached.ExpiresAt <= now || cached.Load.IsFaulted || cached.Load.IsCanceled)
        {
            // Callers share one download, so it must not stop when one of them gives up.
            cached = new CachedFeed(DownloadAsync(url, parse, CancellationToken.None), now + options.Value.FeedCacheDuration);
            _cache[url] = cached;
            foreach (var (key, entry) in _cache)
            {
                if (entry.ExpiresAt <= now) _cache.TryRemove(key, out _);
            }
        }
        return await cached.Load.WaitAsync(ct).ConfigureAwait(false);
    }

    public delegate Task<IReadOnlyList<FeedItem>> ItemParser(Stream stream, CancellationToken ct);

    private sealed record CachedFeed(Task<IReadOnlyList<FeedItem>> Load, DateTimeOffset ExpiresAt);

    private async Task<IReadOnlyList<FeedItem>> DownloadAsync(string url, ItemParser parse, CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient(ClientName);
        for (var attempt = 0; ; attempt++)
        {
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                if (response.Content.Headers.ContentLength > MaxFeedBytes) throw TooBig();
                await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                await using var limited = new LimitedStream(stream, MaxFeedBytes, TooBig);
                return await parse(limited, ct).ConfigureAwait(false);
            }

            var retryable = response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable;
            if (!retryable || attempt >= options.Value.MaxRetries)
            {
                throw new HttpRequestException($"HTTP {(int)response.StatusCode} {response.ReasonPhrase}", null, response.StatusCode);
            }
            await Task.Delay(RetryWait(response, attempt), clock, ct).ConfigureAwait(false);
        }
    }

    private static HttpRequestException TooBig() => new($"Feed is larger than {MaxFeedBytes / (1024 * 1024)} MB.");

    private TimeSpan RetryWait(HttpResponseMessage response, int attempt)
    {
        var retryAfter = response.Headers.RetryAfter;
        var wait = retryAfter?.Delta
            ?? (retryAfter?.Date is { } date ? date - clock.GetUtcNow() : TimeSpan.FromSeconds(2 * Math.Pow(3, attempt)));
        return wait < TimeSpan.Zero ? TimeSpan.Zero : wait > MaxRetryWait ? MaxRetryWait : wait;
    }

    /// <summary>Runs fetches with at most <paramref name="maxParallel"/> at a time; failures become statuses.</summary>
    public static async Task<SourceBatch> RunAllAsync(
        IEnumerable<(string Id, Func<CancellationToken, Task<IReadOnlyList<SourcedItem>>> Fetch)> jobs,
        int maxParallel,
        CancellationToken ct)
    {
        using var gate = new SemaphoreSlim(Math.Max(1, maxParallel));
        var tasks = jobs.Select(async job =>
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                var items = await job.Fetch(ct).ConfigureAwait(false);
                return (Items: items, Status: new SourceStatus(job.Id, true, items.Count));
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or TaskCanceledException or System.Xml.XmlException or System.Text.Json.JsonException or FormatException
                                       && !ct.IsCancellationRequested)
            {
                var error = ex is TaskCanceledException ? "Timed out" : ex.Message;
                return (Items: (IReadOnlyList<SourcedItem>)[], Status: new SourceStatus(job.Id, false, 0, error));
            }
            finally
            {
                gate.Release();
            }
        }).ToList();

        var results = await Task.WhenAll(tasks).ConfigureAwait(false);
        return new SourceBatch(results.SelectMany(r => r.Items).ToList(), results.Select(r => r.Status).ToList());
    }
}
