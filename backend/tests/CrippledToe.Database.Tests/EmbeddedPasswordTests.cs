using CrippledToe.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;

namespace CrippledToe.Database.Tests;

/// <summary>Starts the built-in Postgres itself, because its password is set while it starts.</summary>
public sealed class EmbeddedPasswordTests
{
    private readonly StorageOptions _storage = PostgresFixture.TempStorage();

    [Fact]
    public async Task The_built_in_postgres_only_lets_the_backend_in_also_after_a_restart()
    {
        await using (var database = await StartAsync())
        {
            Notes(database).Update(_ => ["kept"]);
            await AssertNeedsPasswordAsync(database);
        }

        await using var restarted = await StartAsync();

        Assert.Equal(["kept"], Notes(restarted).Read());
        await AssertNeedsPasswordAsync(restarted);
    }

    private static async Task AssertNeedsPasswordAsync(Core.Storage.Database database)
    {
        Assert.Equal(DatabaseMode.Embedded, database.Mode);
        var stranger = new NpgsqlConnectionStringBuilder(database.DataSource!.ConnectionString) { Password = "wrong", Pooling = false };
        await using var connection = new NpgsqlConnection(stranger.ConnectionString);

        var refused = await Assert.ThrowsAsync<PostgresException>(() => connection.OpenAsync());

        Assert.Equal(PostgresErrorCodes.InvalidPassword, refused.SqlState);
    }

    private IStoredValue<List<string>> Notes(Core.Storage.Database database) =>
        new PostgresValueStore(database, _storage, NullLogger<PostgresValueStore>.Instance).Open<List<string>>("notes", () => []);

    private async Task<Core.Storage.Database> StartAsync()
    {
        var database = new Core.Storage.Database(
            Options.Create(new DatabaseOptions()), Options.Create(_storage), [], NullLogger<Core.Storage.Database>.Instance);
        await database.StartAsync();
        return database;
    }
}
