using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace CrippledToe.Portfolio.Exchanges;

/// <summary>Where entered keys are kept, bound from <c>Exchanges</c>.</summary>
public sealed class CredentialStoreOptions
{
    public const string SectionName = "Exchanges";

    /// <summary>Folder for the encrypted key file. Default: <c>%LOCALAPPDATA%\CrippledToe</c> (Windows) or <c>~/.local/share/CrippledToe</c>.</summary>
    public string DataDirectory { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrippledToe");

    public string FilePath => Path.Combine(DataDirectory, "exchange-credentials.json");
}

/// <summary>
/// One JSON file with a Data Protection payload per exchange. Only this backend, with its key ring
/// (DPAPI-protected on Windows), can read it back.
/// </summary>
internal sealed class ProtectedFileCredentialStore(IDataProtectionProvider protection, IOptions<CredentialStoreOptions> options)
    : IExchangeCredentialStore
{
    private readonly IDataProtector _protector = protection.CreateProtector("CrippledToe.ExchangeCredentials.v1");
    private readonly Lock _gate = new();
    private Dictionary<string, ExchangeCredentials>? _cache;

    public ExchangeCredentials? Find(string exchangeId)
    {
        lock (_gate)
        {
            return Load().GetValueOrDefault(exchangeId);
        }
    }

    public void Save(string exchangeId, ExchangeCredentials credentials)
    {
        lock (_gate)
        {
            var all = Load();
            all[exchangeId] = credentials;
            Write(all);
        }
    }

    public bool Delete(string exchangeId)
    {
        lock (_gate)
        {
            var all = Load();
            if (!all.Remove(exchangeId)) return false;
            Write(all);
            return true;
        }
    }

    private Dictionary<string, ExchangeCredentials> Load()
    {
        if (_cache is not null) return _cache;
        var path = options.Value.FilePath;
        _cache = new Dictionary<string, ExchangeCredentials>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path)) return _cache;

        Dictionary<string, string> stored;
        try
        {
            stored = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path)) ?? [];
        }
        catch (JsonException)
        {
            // A damaged file must not break the portfolio: show "not connected" so the user enters the key again.
            return _cache;
        }

        foreach (var (id, payload) in stored)
        {
            try
            {
                var credentials = JsonSerializer.Deserialize<ExchangeCredentials>(_protector.Unprotect(payload));
                if (credentials is not null) _cache[id] = credentials;
            }
            catch (System.Security.Cryptography.CryptographicException)
            {
                // Written with a key ring we no longer have: treat as not connected; the user enters the key again.
            }
        }
        return _cache;
    }

    private void Write(Dictionary<string, ExchangeCredentials> all)
    {
        var path = options.Value.FilePath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var payloads = all.ToDictionary(e => e.Key, e => _protector.Protect(JsonSerializer.Serialize(e.Value)));
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(payloads));
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(temp, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        File.Move(temp, path, overwrite: true);
    }
}
