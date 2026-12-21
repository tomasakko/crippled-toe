using CrippledToe.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;

namespace CrippledToe.Database.Tests;

[Collection(PostgresTests.Name)]
public sealed class StoredValueTests(PostgresFixture postgres)
{
    private sealed record Alert(string Symbol, decimal TargetEur);

    private static PostgresValueStore Store(Core.Storage.Database database, StorageOptions storage) =>
        new(database, storage, NullLogger<PostgresValueStore>.Instance);

    [Fact]
    public async Task A_value_survives_a_restart()
    {
        var storage = PostgresFixture.TempStorage();
        await using var database = await postgres.NewDatabaseAsync(storage);

        Store(database, storage).Open<List<Alert>>("alerts", () => []).Update(all => [.. all, new Alert("BTC", 90_000m)]);
        var reopened = Store(database, storage).Open<List<Alert>>("alerts", () => []).Read();

        Assert.Equal([new Alert("BTC", 90_000m)], reopened);
    }

    [Fact]
    public async Task A_missing_value_is_the_empty_one()
    {
        var storage = PostgresFixture.TempStorage();
        await using var database = await postgres.NewDatabaseAsync(storage);

        Assert.Null(Store(database, storage).Open<Alert?>("rules", () => null).Read());
    }

    [Fact]
    public async Task The_old_json_file_moves_in_once_and_then_the_database_wins()
    {
        var storage = PostgresFixture.TempStorage();
        new JsonFile<List<Alert>>(storage.FileFor("alerts"), () => []).Update(_ => [new Alert("SOL", 150m)]);
        await using var database = await postgres.NewDatabaseAsync(storage);

        var moved = Store(database, storage).Open<List<Alert>>("alerts", () => []);
        Assert.Equal([new Alert("SOL", 150m)], moved.Read());
        moved.Update(_ => []);

        Assert.Empty(Store(database, storage).Open<List<Alert>>("alerts", () => []).Read());
        Assert.True(File.Exists(storage.FileFor("alerts")));
    }

    [Fact]
    public async Task A_restarted_backend_keeps_the_tables_and_their_rows()
    {
        var storage = PostgresFixture.TempStorage();
        var connectionString = await postgres.CreateDatabaseAsync();
        await using (var first = await PostgresFixture.StartAsync(connectionString, storage))
        {
            Store(first, storage).Open<List<Alert>>("alerts", () => []).Update(_ => [new Alert("ETH", 3_000m)]);
        }

        await using var second = await PostgresFixture.StartAsync(connectionString, storage);

        Assert.Equal(DatabaseMode.External, second.Mode);
        Assert.Single(Store(second, storage).Open<List<Alert>>("alerts", () => []).Read());
    }
}
