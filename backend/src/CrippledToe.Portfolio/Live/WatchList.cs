namespace CrippledToe.Portfolio.Live;

/// <summary>
/// Which coins someone is watching, per watcher (one per app connection). The union is what the
/// ticker feed subscribes to; <see cref="WaitForChangeAsync"/> wakes the feed when it changes.
/// </summary>
internal sealed class WatchList
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, IReadOnlySet<string>> _byWatcher = new(StringComparer.Ordinal);
    private IReadOnlySet<string> _symbols = new HashSet<string>();
    private TaskCompletionSource _changed = NewSignal();

    public IReadOnlySet<string> Symbols
    {
        get
        {
            lock (_gate) return _symbols;
        }
    }

    public void Set(string watcherId, IReadOnlySet<string> symbols)
    {
        lock (_gate)
        {
            if (symbols.Count == 0) _byWatcher.Remove(watcherId);
            else _byWatcher[watcherId] = symbols;
            Recalculate();
        }
    }

    public void Remove(string watcherId) => Set(watcherId, new HashSet<string>());

    /// <summary>Completes the next time <see cref="Symbols"/> changes.</summary>
    public Task WaitForChangeAsync(CancellationToken ct)
    {
        lock (_gate) return _changed.Task.WaitAsync(ct);
    }

    private void Recalculate()
    {
        var union = _byWatcher.Values.SelectMany(s => s).ToHashSet(StringComparer.Ordinal);
        if (union.SetEquals(_symbols)) return;
        _symbols = union;
        var changed = _changed;
        _changed = NewSignal();
        changed.SetResult();
    }

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
