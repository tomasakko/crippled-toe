using System.Security.Cryptography;
using Npgsql;

namespace CrippledToe.Core.Storage;

/// <summary>
/// The built-in Postgres starts without a password, so any program on the machine could get in as its superuser.
/// This gives it one, kept next to its data and readable by this user only.
/// </summary>
internal static class EmbeddedPassword
{
    internal const string FileName = "password";

    private const int PasswordLength = 64;

    private const string PasswordOnlyRules = """
        # Written by the backend: every connection needs the password.
        local all all scram-sha-256
        host all all 127.0.0.1/32 scram-sha-256
        host all all ::1/128 scram-sha-256

        """;

    /// <summary>Makes sure the server at <paramref name="connectionString"/> asks for a password, and returns the connection string with it.</summary>
    public static async Task<string> RequireAsync(string connectionString, string folder, CancellationToken ct)
    {
        var file = Path.Combine(folder, FileName);
        // Saved before the server gets it, so a crash in between can't lock us out.
        if (!File.Exists(file)) PrivateFile.Write(file, RandomNumberGenerator.GetHexString(PasswordLength));
        var password = (await File.ReadAllTextAsync(file, ct).ConfigureAwait(false)).Trim();

        var withPassword = new NpgsqlConnectionStringBuilder(connectionString) { Password = password }.ConnectionString;
        await using var server = NpgsqlDataSource.Create(withPassword);
        var rulesFile = (string)(await RunAsync(server, "SHOW hba_file", ct).ConfigureAwait(false))!;
        if (await File.ReadAllTextAsync(rulesFile, ct).ConfigureAwait(false) == PasswordOnlyRules) return withPassword;

        // ALTER ROLE takes no parameters; escaped, because the file could have been edited by hand.
        await RunAsync(server, $"ALTER ROLE CURRENT_USER PASSWORD '{password.Replace("'", "''", StringComparison.Ordinal)}'", ct).ConfigureAwait(false);
        PrivateFile.Write(rulesFile, PasswordOnlyRules);
        await RunAsync(server, "SELECT pg_reload_conf()", ct).ConfigureAwait(false);
        return withPassword;
    }

    private static async Task<object?> RunAsync(NpgsqlDataSource server, string sql, CancellationToken ct)
    {
        await using var command = server.CreateCommand(sql);
        return await command.ExecuteScalarAsync(ct).ConfigureAwait(false);
    }
}
