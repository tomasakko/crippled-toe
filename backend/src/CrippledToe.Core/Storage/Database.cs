using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MysticMind.PostgresEmbed;
using Npgsql;

namespace CrippledToe.Core.Storage;

/// <summary>Tables one feature keeps in Postgres. Every registered schema is created at start.</summary>
public interface IDatabaseSchema
{
    /// <summary>SQL that creates the tables when they are missing and leaves existing ones alone.</summary>
    string CreateTablesSql { get; }
}

/// <summary>
/// The Postgres database, started by <see cref="StartAsync"/> before the app runs. With <see cref="DatabaseMode.Embedded"/>
/// it runs its own Postgres server (data under <c>Storage:DataDirectory</c>\postgres). When that server can't start
/// on its very first run, the backend goes on with JSON files instead, so it still starts.
/// </summary>
public sealed partial class Database(
    IOptions<DatabaseOptions> options,
    IOptions<StorageOptions> storage,
    IEnumerable<IDatabaseSchema> schemas,
    ILogger<Database> logger) : IAsyncDisposable
{
    private const string InstanceName = "crippled-toe";

    /// <summary>Linux machines don't all have en_US.UTF-8, the library's default; C.UTF-8 is everywhere.</summary>
    internal static readonly string? EmbeddedLocale = OperatingSystem.IsLinux() ? "C.UTF-8" : null;

    private PgServer? _server;
    private NpgsqlDataSource? _dataSource;

    /// <summary>Null when the backend stores files instead.</summary>
    /// <exception cref="InvalidOperationException">Not started yet: storage read earlier would quietly go to files.</exception>
    public NpgsqlDataSource? DataSource =>
        IsStarted ? _dataSource : throw new InvalidOperationException("Start the database before using storage.");

    /// <summary>What storage is in use after <see cref="StartAsync"/>.</summary>
    public DatabaseMode Mode { get; private set; } = DatabaseMode.Files;

    public bool IsStarted { get; private set; }

    public async Task StartAsync(CancellationToken ct = default)
    {
        if (IsStarted) throw new InvalidOperationException("The database is already started.");
        var o = options.Value;
        var connectionString = o.Mode switch
        {
            DatabaseMode.External => string.IsNullOrWhiteSpace(o.ConnectionString)
                ? throw new InvalidOperationException("Database:Mode is External, so set Database:ConnectionString too.")
                : o.ConnectionString,
            DatabaseMode.Embedded => await StartEmbeddedAsync(o, ct).ConfigureAwait(false),
            _ => null,
        };
        IsStarted = true;
        if (connectionString is null) return;

        _dataSource = NpgsqlDataSource.Create(connectionString);
        await using (var connection = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false))
        {
            foreach (var schema in schemas.Prepend(PostgresValueStore.Schema))
            {
                await using var command = new NpgsqlCommand(schema.CreateTablesSql, connection);
                await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }
        }
        Mode = o.Mode;
        LogStarted(logger, Mode);
    }

    private async Task<string?> StartEmbeddedAsync(DatabaseOptions o, CancellationToken ct)
    {
        var folder = storage.Value.PathFor("postgres");
        var firstRun = !Directory.Exists(folder);
        _server = new PgServer(new PgServerOptions
        {
            PgVersion = o.EmbeddedVersion,
            InstanceName = InstanceName,
            DbDir = folder,
            StartupTimeout = o.EmbeddedStartupTimeout,
            Logger = logger,
            ServerParams = new Dictionary<string, string> { ["timezone"] = "UTC" },
            Locale = EmbeddedLocale,
        });
        try
        {
            if (firstRun) LogDownloading(logger);
            await _server.StartAsync(ct).ConfigureAwait(false);
            return await EmbeddedPassword.RequireAsync(_server.ConnectionString, folder, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (firstRun && ex is not OperationCanceledException)
        {
            // Nothing was ever stored in this database, so the files lose nothing.
            LogEmbeddedFailed(logger, ex);
            await _server.DisposeAsync().ConfigureAwait(false);
            _server = null;
            TryDelete(folder); // so the next start counts as a first run again
            return null;
        }
    }

    private static void TryDelete(string folder)
    {
        try
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_dataSource is not null) await _dataSource.DisposeAsync().ConfigureAwait(false);
        if (_server is not null) await _server.DisposeAsync().ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Storing data in Postgres ({Mode})")]
    private static partial void LogStarted(ILogger logger, DatabaseMode mode);

    [LoggerMessage(Level = LogLevel.Information, Message = "First start: downloading Postgres (about 25 MB), this takes a minute")]
    private static partial void LogDownloading(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "The built-in Postgres could not start, so data stays in JSON files for now")]
    private static partial void LogEmbeddedFailed(ILogger logger, Exception exception);
}
