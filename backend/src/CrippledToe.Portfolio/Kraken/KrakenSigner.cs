using System.Security.Cryptography;
using System.Text;

namespace CrippledToe.Portfolio.Kraken;

/// <summary>Kraken's request signature: HMAC-SHA512 of path + SHA256(nonce + form body), with the base64 private key.</summary>
internal static class KrakenSigner
{
    /// <exception cref="FormatException">The private key is not base64.</exception>
    public static string Sign(string privateKey, string path, long nonce, string formBody)
    {
        var bodyHash = SHA256.HashData(Encoding.UTF8.GetBytes(nonce.ToString(System.Globalization.CultureInfo.InvariantCulture) + formBody));
        byte[] message = [.. Encoding.UTF8.GetBytes(path), .. bodyHash];
        return Convert.ToBase64String(HMACSHA512.HashData(Convert.FromBase64String(privateKey), message));
    }
}
