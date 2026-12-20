namespace CrippledToe.Core;

/// <summary>Where the backend keeps its own data (alerts, devices, money rules), bound from <c>Storage</c>.</summary>
public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>Default: <c>%LOCALAPPDATA%\CrippledToe</c> (Windows) or <c>~/.local/share/CrippledToe</c>.</summary>
    public string DataDirectory { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrippledToe");

    public string PathFor(string fileName) => Path.Combine(DataDirectory, fileName);
}
