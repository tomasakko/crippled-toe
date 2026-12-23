namespace CrippledToe.Core.Storage;

/// <summary>The daily database backup, bound from <c>Backup</c>.</summary>
public sealed class BackupOptions
{
    public const string SectionName = "Backup";

    public bool Enabled { get; set; } = true;

    /// <summary>Another disk or a synced folder, which must exist. Default: <c>backups</c> in the data folder.</summary>
    public string? Folder { get; set; }

    /// <summary>How many daily backups to keep; older ones are deleted.</summary>
    public int Keep { get; set; } = 30;
}
