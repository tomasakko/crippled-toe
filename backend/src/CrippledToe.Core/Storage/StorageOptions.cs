namespace CrippledToe.Core.Storage;

/// <summary>Where the backend keeps its own data (database, or files), bound from <c>Storage</c>.</summary>
public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>Default: <c>%LOCALAPPDATA%\CrippledToe</c> (Windows) or <c>~/.local/share/CrippledToe</c>.</summary>
    public static readonly string DefaultDataDirectory =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrippledToe");

    public string DataDirectory { get; set; } = DefaultDataDirectory;

    public string PathFor(string fileName) => Path.Combine(DataDirectory, fileName);

    /// <summary>The JSON file of a stored value, e.g. <c>alerts.json</c>.</summary>
    public string FileFor(string valueName) => PathFor(FileNameFor(valueName));

    internal static string FileNameFor(string valueName) => valueName + ".json";
}
