using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace CrippledToe.Portfolio;

/// <summary>Tiny in-memory cache with per-entry expiry. Concurrent misses for one key share a single fetch.</summary>
internal sealed class TimedCache(TimeProvider clock)
{
    private readonly ConcurrentDictionary<string, (DateTimeOffset Expires, object Value)> _entries = new();

    private readonly ConcurrentDictionary<string, SemaphoreSlim> _gates = new(StringComparer.Ordinal);

    public async Task<T> GetOrAddAsync<T>(string key, TimeSpan duration, Func<Task<T>> fetch, Func<T, bool>? isWorthKeeping = null)
        where T : notnull
    {
        if (TryGetFresh<T>(key, out var cached)) return cached;

        var gate = _gates.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (TryGetFresh<T>(key, out cached)) return cached;
            var value = await fetch().ConfigureAwait(false);
            if (isWorthKeeping?.Invoke(value) != false) _entries[key] = (clock.GetUtcNow() + duration, value);
            return value;
        }
        finally
        {
            gate.Release();
        }
    }

    private bool TryGetFresh<T>(string key, [MaybeNullWhen(false)] out T value)
        where T : notnull
    {
        if (_entries.TryGetValue(key, out var hit) && hit.Expires > clock.GetUtcNow() && hit.Value is T cached)
        {
            value = cached;
            return true;
        }
        value = default;
        return false;
    }
}
