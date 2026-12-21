using System.Diagnostics.CodeAnalysis;
using CrippledToe.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MysticMind.PostgresEmbed;
using Npgsql;

namespace CrippledToe.Database.Tests;

/// <summary>
/// One Postgres server for all tests: the one in <c>CRIPPLED_TOE_TEST_POSTGRES</c> (a connection string), or else
/// a throwaway embedded server. Postgres refuses to run as root, so run the tests as a normal user.
/// </summary>
[SuppressMessage("Reliability", "CA1001", Justification = "xUnit disposes it through IAsyncLifetime.")]
public sealed class PostgresFixture : IAsyncLifetime
{
    private PgServer? _server;
    private string _admin = "";

    public async Task InitializeAsync()
    {
        if (Environment.GetEnvironmentVariable("CRIPPLED_TOE_TEST_POSTGRES") is { Length: > 0 } given)
        {
            _admin = given;
            return;
        }
        _server = new PgServer(new PgServerOptions
        {
            PgVersion = "17",
            DbDir = Directory.CreateTempSubdirectory("crippled-toe-pg-").FullName,
            Locale = Core.Storage.Database.EmbeddedLocale,
        });
        await _server.StartAsync();
        _admin = _server.ConnectionString;
    }

    public async Task DisposeAsync()
    {
        if (_server is not null) await _server.DisposeAsync();
    }

    /// <summary>A started <see cref="Core.Storage.Database"/> on a new, empty database of its own.</summary>
    public async Task<Core.Storage.Database> NewDatabaseAsync(StorageOptions? storage = null, params IDatabaseSchema[] schemas) =>
        await StartAsync(await CreateDatabaseAsync(), storage ?? TempStorage(), schemas);

    /// <summary>The connection string of a new, empty database.</summary>
    public async Task<string> CreateDatabaseAsync()
    {
        var name = "test_" + Guid.NewGuid().ToString("N");
        await using var admin = new NpgsqlConnection(_admin);
        await admin.OpenAsync();
        await using var create = new NpgsqlCommand($"CREATE DATABASE {name}", admin);
        await create.ExecuteNonQueryAsync();
        return new NpgsqlConnectionStringBuilder(_admin) { Database = name }.ConnectionString;
    }

    /// <summary>The backend's start against <paramref name="connectionString"/>, creating any missing tables.</summary>
    public static async Task<Core.Storage.Database> StartAsync(string connectionString, StorageOptions storage, params IDatabaseSchema[] schemas)
    {
        var database = new Core.Storage.Database(
            Options.Create(new DatabaseOptions { Mode = DatabaseMode.External, ConnectionString = connectionString }),
            Options.Create(storage),
            schemas,
            NullLogger<Core.Storage.Database>.Instance);
        await database.StartAsync();
        return database;
    }

    public static StorageOptions TempStorage() =>
        new() { DataDirectory = Directory.CreateTempSubdirectory("crippled-toe-db-tests-").FullName };
}

[CollectionDefinition(Name)]
public sealed class PostgresTests : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Postgres";
}
