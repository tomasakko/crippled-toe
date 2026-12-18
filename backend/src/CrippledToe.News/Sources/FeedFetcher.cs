using System.Net;
using CrippledToe.News.Parsing;
using Microsoft.Extensions.Options;

namespace CrippledToe.News.Sources;

/// <summary>Downloads and parses one feed. Named HttpClient: <see cref="ClientName"/>.</summary>
internal sealed class FeedFetcher(IHttpClientFactory httpClientFactory, IOptions<NewsReaderOptions> options, TimeProvider clock)
{
    public const string ClientName = "CrippledToe.News";

    private static readonly TimeSpan MaxRetryWait = TimeSpan.FromSeconds(30);

    public async Task<IReadOnlyList<FeedItem>> FetchAsync(string url, CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient(ClientName);
        for (var attempt = 0; ; attempt++)
        {
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                return await FeedParser.ParseAsync(stream, ct).ConfigureAwait(false);
            }

            var retryable = response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable;
            if (!retryable || attempt >= options.Value.MaxRetries)
            {
                throw new HttpRequestException($"HTTP {(int)response.StatusCode} {response.ReasonPhrase}", null, response.StatusCode);
            }
            await Task.Delay(RetryWait(response, attempt), clock, ct).ConfigureAwait(false);
        }
    }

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
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Xml.XmlException or FormatException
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
