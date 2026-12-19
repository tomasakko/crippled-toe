using System.Collections.Concurrent;

namespace CrippledToe.Portfolio;

/// <summary>Tiny in-memory cache with per-entry expiry. Concurrent misses may both fetch; the last one wins.</summary>
internal sealed class TimedCache(TimeProvider clock)
{
    private readonly ConcurrentDictionary<string, (DateTimeOffset Expires, object Value)> _entries = new();

    public async Task<T> GetOrAddAsync<T>(string key, TimeSpan duration, Func<Task<T>> fetch)
        where T : notnull
    {
        var now = clock.GetUtcNow();
        if (_entries.TryGetValue(key, out var hit) && hit.Expires > now && hit.Value is T cached)
        {
            return cached;
        }
        var value = await fetch().ConfigureAwait(false);
        _entries[key] = (clock.GetUtcNow() + duration, value);
        return value;
    }
}
