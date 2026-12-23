using System.Globalization;
using System.IO.Compression;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CrippledToe.Core.Storage;

/// <summary>
/// Once a day, every stored value in one zip, as the JSON files a new backend moves in on its first start.
/// So a backup restores on any machine. News is left out (it is read again), and so are the exchange keys.
/// </summary>
internal sealed partial class DatabaseBackup(
    Database database,
    IOptions<BackupOptions> options,
    IOptions<StorageOptions> storage,
    TimeProvider clock,
    ILogger<DatabaseBackup> logger) : PeriodicJob(FirstRunAfter, CheckEvery, clock, logger)
{
    private const string FilePrefix = "crippled-toe-";
    private const string FileExtension = ".zip";
    private const string DefaultFolder = "backups";

    private static readonly TimeSpan FirstRunAfter = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan CheckEvery = TimeSpan.FromHours(1);

    protected override bool IsEnabled => options.Value.Enabled && database.DataSource is not null;

    public override async Task RunOnceAsync(CancellationToken ct)
    {
        var folder = Folder();
        var file = Path.Combine(folder, FilePrefix + Clock.GetLocalNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + FileExtension);
        if (File.Exists(file)) return;

        var values = await ReadValuesAsync(ct).ConfigureAwait(false);
        if (values.Count == 0) return;

        PrivateFile.Write(file, stream => WriteZip(stream, values));
        DeleteOldBackups(folder);
        LogSaved(logger, file);
    }

    private string Folder()
    {
        var chosen = options.Value.Folder;
        if (string.IsNullOrWhiteSpace(chosen)) return storage.Value.PathFor(DefaultFolder);
        // Creating it would quietly back up to this machine's own disk when a drive is not plugged in.
        return Directory.Exists(chosen) ? chosen : throw new DirectoryNotFoundException($"Backup:Folder '{chosen}' does not exist.");
    }

    private async Task<List<(string Name, string Json)>> ReadValuesAsync(CancellationToken ct)
    {
        await using var command = database.DataSource!.CreateCommand("SELECT name, value::text FROM stored_values ORDER BY name");
        await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
        var values = new List<(string, string)>();
        while (await reader.ReadAsync(ct).ConfigureAwait(false)) values.Add((reader.GetString(0), reader.GetString(1)));
        return values;
    }

    private static void WriteZip(Stream stream, List<(string Name, string Json)> values)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create);
        foreach (var (name, json) in values)
        {
            using var writer = new StreamWriter(zip.CreateEntry(StorageOptions.FileNameFor(name)).Open());
            writer.Write(json);
        }
    }

    /// <summary>The names hold the date, so sorting by name sorts by age.</summary>
    private void DeleteOldBackups(string folder)
    {
        var newestFirst = Directory.GetFiles(folder, FilePrefix + "*" + FileExtension).OrderDescending(StringComparer.Ordinal);
        foreach (var old in newestFirst.Skip(options.Value.Keep)) File.Delete(old);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Backed up to {File}")]
    private static partial void LogSaved(ILogger logger, string file);
}
