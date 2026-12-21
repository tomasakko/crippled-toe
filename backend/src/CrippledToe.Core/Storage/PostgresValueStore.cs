using System.Text.Json;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;

namespace CrippledToe.Core.Storage;

/// <summary>
/// Every value as one JSON row in the <c>stored_values</c> table. The backend is the only writer, so each value is
/// read once and then served from memory (see <see cref="CachedValue{T}"/>).
/// </summary>
internal sealed partial class PostgresValueStore(Database database, StorageOptions storage, ILogger<PostgresValueStore> logger) : IValueStore
{
    public static readonly IDatabaseSchema Schema = new SchemaSql();

    public IStoredValue<T> Open<T>(string name, Func<T> empty) =>
        new PostgresValue<T>(database.DataSource!, name, empty, storage.FileFor(name), logger);

    private sealed class SchemaSql : IDatabaseSchema
    {
        public string CreateTablesSql => """
            CREATE TABLE IF NOT EXISTS stored_values (
                name text PRIMARY KEY,
                value jsonb NOT NULL,
                updated_at timestamptz NOT NULL DEFAULT now()
            );
            """;
    }

    private sealed class PostgresValue<T>(NpgsqlDataSource db, string name, Func<T> empty, string oldFile, ILogger logger)
        : CachedValue<T>(empty)
    {
        protected override T? Load()
        {
            using var command = db.CreateCommand("SELECT value FROM stored_values WHERE name = $1");
            command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = name });
            if (command.ExecuteScalar() is string json) return JsonSerializer.Deserialize<T>(json, StoredJson.Options);

            // First use of the database: bring over what the JSON file held. The file stays as a backup.
            var fromFile = JsonFile<T>.ReadFile(oldFile);
            if (fromFile is null) return default;
            Save(fromFile);
            LogMoved(logger, oldFile);
            return fromFile;
        }

        protected override void Save(T value)
        {
            using var command = db.CreateCommand("""
                INSERT INTO stored_values (name, value, updated_at) VALUES ($1, $2, now())
                ON CONFLICT (name) DO UPDATE SET value = excluded.value, updated_at = excluded.updated_at
                """);
            command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = name });
            command.Parameters.Add(new NpgsqlParameter<string>
            {
                TypedValue = JsonSerializer.Serialize(value, StoredJson.Options),
                NpgsqlDbType = NpgsqlDbType.Jsonb,
            });
            command.ExecuteNonQuery();
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Moved {File} into Postgres")]
    private static partial void LogMoved(ILogger logger, string file);
}
