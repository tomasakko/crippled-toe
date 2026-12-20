using System.Text.Json;
using System.Text.Json.Serialization;

namespace CrippledToe.Core;

/// <summary>
/// One value kept in one JSON file, read once and written atomically (temp file, then move). Enough for a
/// single-user backend; a database comes when several users or larger data need it.
/// </summary>
public sealed class JsonFile<T>(string path, Func<T> empty)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly Lock _gate = new();
    private T? _value;
    private bool _loaded;

    /// <summary>The stored value, or <c>empty()</c> when the file is missing or damaged.</summary>
    public T Read()
    {
        lock (_gate) return Load();
    }

    /// <summary>Changes the value under the lock and saves it. Returns what <paramref name="change"/> returned.</summary>
    public TResult Update<TResult>(Func<T, (T Value, TResult Result)> change)
    {
        lock (_gate)
        {
            var (value, result) = change(Load());
            Save(value);
            return result;
        }
    }

    /// <summary>Changes the value under the lock and saves it.</summary>
    public void Update(Func<T, T> change) => Update(value => (change(value), 0));

    public void Write(T value)
    {
        lock (_gate) Save(value);
    }

    private T Load()
    {
        if (_loaded) return _value!;
        _loaded = true;
        try
        {
            _value = File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json) ?? empty() : empty();
        }
        catch (JsonException)
        {
            // A damaged file must not stop the backend; it starts over and the next save replaces it.
            _value = empty();
        }
        return _value;
    }

    private void Save(T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(value, Json));
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(temp, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        File.Move(temp, path, overwrite: true);
        _value = value;
        _loaded = true;
    }
}
