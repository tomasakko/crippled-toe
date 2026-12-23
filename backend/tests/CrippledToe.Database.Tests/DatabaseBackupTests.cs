using System.IO.Compression;
using CrippledToe.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace CrippledToe.Database.Tests;

[Collection(PostgresTests.Name)]
public sealed class DatabaseBackupTests(PostgresFixture postgres)
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 23, 2, 0, 0, TimeSpan.Zero));
    private readonly StorageOptions _storage = PostgresFixture.TempStorage();

    private string[] Backups() => Directory.Exists(_storage.PathFor("backups"))
        ? [.. Directory.GetFiles(_storage.PathFor("backups")).Select(f => Path.GetFileName(f)!).Order()]
        : [];

    private async Task BackUpAsync(Core.Storage.Database database, BackupOptions? options = null)
    {
        using var backup = new DatabaseBackup(
            database, Options.Create(options ?? new BackupOptions()), Options.Create(_storage), _clock, NullLogger<DatabaseBackup>.Instance);
        await backup.RunOnceAsync(CancellationToken.None);
    }

    private static IStoredValue<List<string>> Notes(Core.Storage.Database database, StorageOptions storage) =>
        new PostgresValueStore(database, storage, NullLogger<PostgresValueStore>.Instance).Open<List<string>>("notes", () => []);

    [Fact]
    public async Task A_backup_unpacked_in_a_new_data_folder_restores_everything()
    {
        await using var database = await postgres.NewDatabaseAsync(_storage);
        Notes(database, _storage).Update(_ => ["one", "€ two"]);
        await BackUpAsync(database);

        var otherMachine = PostgresFixture.TempStorage();
        await ZipFile.ExtractToDirectoryAsync(_storage.PathFor("backups/crippled-toe-2026-12-23.zip"), otherMachine.DataDirectory);
        await using var restored = await postgres.NewDatabaseAsync(otherMachine);

        Assert.Equal(["one", "€ two"], Notes(restored, otherMachine).Read());
    }

    [Fact]
    public async Task One_backup_a_day_and_only_the_newest_are_kept()
    {
        await using var database = await postgres.NewDatabaseAsync(_storage);
        await BackUpAsync(database);
        Assert.Empty(Backups()); // nothing stored yet

        Notes(database, _storage).Update(_ => ["one"]);
        for (var day = 0; day < 3; day++)
        {
            await BackUpAsync(database, new BackupOptions { Keep = 2 });
            await BackUpAsync(database, new BackupOptions { Keep = 2 });
            _clock.Advance(TimeSpan.FromDays(1));
        }

        Assert.Equal(["crippled-toe-2026-12-24.zip", "crippled-toe-2026-12-25.zip"], Backups());
    }

    [Fact]
    public async Task A_drive_that_is_not_plugged_in_is_an_error_not_a_backup_elsewhere()
    {
        await using var database = await postgres.NewDatabaseAsync(_storage);
        var missing = _storage.PathFor("usb-drive");

        await Assert.ThrowsAsync<DirectoryNotFoundException>(() => BackUpAsync(database, new BackupOptions { Folder = missing }));
        Assert.False(Directory.Exists(missing));
    }
}
