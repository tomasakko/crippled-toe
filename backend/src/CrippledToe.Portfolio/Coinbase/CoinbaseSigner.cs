using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CrippledToe.Portfolio.Coinbase;

/// <summary>Signs a short-lived token (JWT, ES256) that is good for one Coinbase call.</summary>
internal static partial class CoinbaseSigner
{
    // Coinbase refuses anything longer.
    private const int LifetimeSeconds = 120;
    private const int NonceLength = 32;
    private const int KeyBits = 256;

    /// <param name="call">Method, host and path without the query, e.g. <c>GET api.coinbase.com/v2/accounts</c>.</param>
    /// <exception cref="FormatException">The private key is not an ECDSA (P-256) key.</exception>
    public static string CreateToken(string keyName, string privateKey, string call, DateTimeOffset now)
    {
        using var key = ReadKey(privateKey);
        var issuedAt = now.ToUnixTimeSeconds();
        var header = Encode(new { alg = "ES256", typ = "JWT", kid = keyName, nonce = RandomNumberGenerator.GetHexString(NonceLength, lowercase: true) });
        var claims = Encode(new { sub = keyName, iss = "cdp", nbf = issuedAt, exp = issuedAt + LifetimeSeconds, uri = call });
        var content = $"{header}.{claims}";
        var signature = key.SignData(System.Text.Encoding.ASCII.GetBytes(content), HashAlgorithmName.SHA256);
        return $"{content}.{Base64Url.EncodeToString(signature)}";
    }

    private static string Encode<T>(T part) => Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(part));

    /// <summary>
    /// Reads the key however it was pasted: with real line breaks, with <c>\n</c> as text like in Coinbase's
    /// key file, or with the breaks lost in a one-line text field.
    /// </summary>
    private static ECDsa ReadKey(string privateKey)
    {
        var bytes = Convert.FromBase64String(PemNoise().Replace(privateKey, ""));
        var key = ECDsa.Create();
        try
        {
            if (privateKey.Contains("BEGIN PRIVATE KEY", StringComparison.Ordinal)) key.ImportPkcs8PrivateKey(bytes, out _);
            else key.ImportECPrivateKey(bytes, out _);
            if (key.KeySize != KeyBits) throw new FormatException("Not a P-256 key.");
            return key;
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            key.Dispose();
            throw new FormatException("Not an ECDSA private key.", ex);
        }
    }

    [GeneratedRegex(@"-----[A-Z ]+-----|\\n|\s")]
    private static partial Regex PemNoise();
}
