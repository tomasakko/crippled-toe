using System.Security.Cryptography;
using System.Text;

namespace CrippledToe.Portfolio.Bitvavo;

/// <summary>Bitvavo's request signature: HMAC-SHA256 of timestamp + method + path (with <c>/v2</c>) + body, hex.</summary>
internal static class BitvavoSigner
{
    public static string Sign(string secret, long timestampMs, string method, string pathAndQuery, string body = "")
    {
        var message = string.Concat(timestampMs.ToString(System.Globalization.CultureInfo.InvariantCulture), method, pathAndQuery, body);
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(message));
        return Convert.ToHexStringLower(hash);
    }
}
