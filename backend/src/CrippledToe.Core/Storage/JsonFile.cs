using System.Text.Json;

namespace CrippledToe.Core.Storage;

/// <summary>
/// One value kept in one JSON file, written atomically (temp file, then move). Used when <c>Database:Mode</c>
/// is <c>Files</c>, and read once to move the files into Postgres.
/// </summary>
public sealed class JsonFile<T>(string path, Func<T> empty) : CachedValue<T>(empty)
{
    /// <summary>The value in the file, or null when there is no readable file.</summary>
    /// <remarks>A damaged file must not stop the backend; it starts over and the next save replaces it.</remarks>
    internal static T? ReadFile(string path)
    {
        if (!File.Exists(path)) return default;
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), StoredJson.Options);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    protected override T? Load() => ReadFile(path);

    protected override void Save(T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(value, StoredJson.Options));
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(temp, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        File.Move(temp, path, overwrite: true);
    }
}

/// <summary>Every value in its own JSON file in the data folder.</summary>
public sealed class FileValueStore(StorageOptions storage) : IValueStore
{
    public IStoredValue<T> Open<T>(string name, Func<T> empty) => new JsonFile<T>(storage.FileFor(name), empty);
}
