namespace CrippledToe.Core.Storage;

/// <summary>
/// One value the backend keeps (the alerts, the money rules, ...), read once and changed as a whole under a lock.
/// Stored as a JSON file or as a row in Postgres, depending on <see cref="DatabaseOptions.Mode"/>.
/// </summary>
public interface IStoredValue<T>
{
    /// <summary>The stored value, or the empty value when there is none yet.</summary>
    T Read();

    /// <summary>Changes the value under the lock and saves it. Returns what <paramref name="change"/> returned.</summary>
    TResult Update<TResult>(Func<T, (T Value, TResult Result)> change);

    /// <summary>Changes the value under the lock and saves it.</summary>
    void Update(Func<T, T> change);
}

/// <summary>Hands out the stored values by name, e.g. "alerts".</summary>
public interface IValueStore
{
    /// <param name="name">Lower-case letters and dashes; also the JSON file name without <c>.json</c>.</param>
    /// <param name="empty">The value before anything was saved.</param>
    IStoredValue<T> Open<T>(string name, Func<T> empty);
}

/// <summary>
/// A value loaded once and then kept in memory. The backend is its only writer, so memory stays in step with storage.
/// </summary>
public abstract class CachedValue<T>(Func<T> empty) : IStoredValue<T>
{
    private readonly Lock _gate = new();
    private T? _value;
    private bool _loaded;

    public T Read()
    {
        lock (_gate) return Current();
    }

    public TResult Update<TResult>(Func<T, (T Value, TResult Result)> change)
    {
        lock (_gate)
        {
            var (value, result) = change(Current());
            Save(value);
            _value = value;
            return result;
        }
    }

    public void Update(Func<T, T> change) => Update(value => (change(value), 0));

    /// <summary>The stored value, or null when nothing was stored yet.</summary>
    protected abstract T? Load();

    protected abstract void Save(T value);

    private T Current()
    {
        if (_loaded) return _value!;
        _value = Load() ?? empty();
        _loaded = true;
        return _value;
    }
}
