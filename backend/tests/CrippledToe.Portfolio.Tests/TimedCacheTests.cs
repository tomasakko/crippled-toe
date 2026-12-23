using Microsoft.Extensions.Time.Testing;

namespace CrippledToe.Portfolio.Tests;

public sealed class TimedCacheTests
{
    [Fact]
    public async Task Callers_at_the_same_time_share_one_fetch_and_a_failure_is_not_kept()
    {
        var cache = new TimedCache(new FakeTimeProvider());
        var answer = new TaskCompletionSource<string>();
        var fetches = 0;
        Task<string> Get() => cache.GetOrAddAsync("tickers", TimeSpan.FromSeconds(10), () =>
        {
            fetches++;
            return answer.Task;
        });

        var first = Get();
        var second = Get();
        answer.SetException(new HttpRequestException("down"));
        await Assert.ThrowsAsync<HttpRequestException>(() => first);
        await Assert.ThrowsAsync<HttpRequestException>(() => second); // tried again for itself
        Assert.Equal(2, fetches);

        answer = new TaskCompletionSource<string>();
        var third = Get();
        var fourth = Get();
        answer.SetResult("prices");

        Assert.Equal(["prices", "prices"], await Task.WhenAll(third, fourth));
        Assert.Equal(3, fetches);
    }
}
