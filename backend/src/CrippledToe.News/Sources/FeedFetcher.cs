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

    private readonly Lock _cacheGate = new();
    private readonly Dictionary<string, CachedFeed> _cache = new(StringComparer.Ordinal);

    /// <summary>
    /// The feed's items, shared for <see cref="NewsReaderOptions.FeedCacheDuration"/>: reading news for several coins
    /// would otherwise download every publisher feed once per coin.
    /// </summary>
    public Task<IReadOnlyList<FeedItem>> FetchAsync(string url, CancellationToken ct) =>
        FetchAsync(url, FeedParser.ParseAsync, ct);

    /// <summary>Same, for a source whose answer isn't RSS or Atom, e.g. a JSON search API.</summary>
    public async Task<IReadOnlyList<FeedItem>> FetchAsync(string url, ItemParser parse, CancellationToken ct)
    {
        Task<IReadOnlyList<FeedItem>> load;
        lock (_cacheGate) load = CachedOrNew(url, parse);
        return await load.WaitAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Callers share one download, so it doesn't stop when one of them gives up.</summary>
    private Task<IReadOnlyList<FeedItem>> CachedOrNew(string url, ItemParser parse)
    {
        var now = clock.GetUtcNow();
        if (_cache.TryGetValue(url, out var cached) && cached.ExpiresAt > now && cached.Load is { IsFaulted: false, IsCanceled: false })
        {
            return cached.Load;
        }
        foreach (var expired in _cache.Where(c => c.Value.ExpiresAt <= now).Select(c => c.Key).ToList()) _cache.Remove(expired);
        var load = DownloadAsync(url, parse);
        _cache[url] = new CachedFeed(load, now + options.Value.FeedCacheDuration);
        return load;
    }

    public delegate Task<IReadOnlyList<FeedItem>> ItemParser(Stream stream, CancellationToken ct);

    private sealed record CachedFeed(Task<IReadOnlyList<FeedItem>> Load, DateTimeOffset ExpiresAt);

    private async Task<IReadOnlyList<FeedItem>> DownloadAsync(string url, ItemParser parse)
    {
        var client = httpClientFactory.CreateClient(ClientName);
        for (var attempt = 0; ; attempt++)
        {
            // HttpClient.Timeout stops at the headers here; a feed that stalls halfway must time out too.
            using var timeout = new CancellationTokenSource(options.Value.RequestTimeout, clock);
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                if (response.Content.Headers.ContentLength > MaxFeedBytes) throw TooBig();
                await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
                await using var limited = new LimitedStream(stream, MaxFeedBytes, TooBig, timeout.Token);
                return await parse(limited, timeout.Token).ConfigureAwait(false);
            }

            var retryable = response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable;
            if (!retryable || attempt >= options.Value.MaxRetries)
            {
                throw new HttpRequestException($"HTTP {(int)response.StatusCode} {response.ReasonPhrase}", null, response.StatusCode);
            }
            await Task.Delay(RetryWait(response, attempt), clock).ConfigureAwait(false);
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
            catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException or System.Xml.XmlException or System.Text.Json.JsonException or FormatException
                                       && !ct.IsCancellationRequested)
            {
                var error = ex is OperationCanceledException ? "Timed out" : ex.Message;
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
