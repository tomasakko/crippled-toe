using CrippledToe.Core.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CrippledToe.Core;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="Database"/> and <see cref="IValueStore"/>, from the <c>Database</c> and <c>Storage</c>
    /// sections. Call <see cref="Database.StartAsync"/> before the app runs; values go to Postgres once it started.
    /// </summary>
    public static IServiceCollection AddStorage(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<StorageOptions>().Bind(configuration.GetSection(StorageOptions.SectionName));
        services.AddOptions<DatabaseOptions>().Bind(configuration.GetSection(DatabaseOptions.SectionName));
        services.TryAddSingleton<Database>();
        services.TryAddSingleton<IValueStore>(sp =>
        {
            var database = sp.GetRequiredService<Database>();
            var storage = sp.GetRequiredService<IOptions<StorageOptions>>().Value;
            return database.DataSource is null
                ? new FileValueStore(storage)
                : new PostgresValueStore(database, storage, sp.GetRequiredService<ILogger<PostgresValueStore>>());
        });
        return services;
    }

    /// <summary>Registers the daily backup of the database, from the <c>Backup</c> section. Without a database it does nothing.</summary>
    public static IServiceCollection AddDatabaseBackup(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddStorage(configuration);
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<BackupOptions>()
            .Bind(configuration.GetSection(BackupOptions.SectionName))
            .Validate(o => o.Keep >= 1, "Backup:Keep must be at least 1.");
        services.AddHostedService<DatabaseBackup>();
        return services;
    }
}
