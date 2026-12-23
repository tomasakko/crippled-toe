using System.Buffers.Text;

namespace CrippledToe.Alerts.Push;

/// <summary>The keys a browser gives with its push address, to encrypt messages only it can read.</summary>
public sealed record WebPushClientKeys(string P256dh, string Auth);

/// <summary>Checks what a browser hands over before the backend sends anything to it.</summary>
internal static class WebPushSubscription
{
    /// <summary>First byte of an uncompressed P-256 public key.</summary>
    public const byte UncompressedPoint = 0x04;

    private const int PublicKeyLength = 65;
    private const int AuthSecretLength = 16;

    // Apple, Google, Mozilla and Microsoft. Nothing else, so the backend can't be made to call other addresses.
    private static readonly string[] PushServices =
        [".push.apple.com", "fcm.googleapis.com", "jmt17.google.com", ".push.services.mozilla.com", ".notify.windows.com"];

    public static bool IsValid(string endpoint, WebPushClientKeys keys) =>
        IsPushServiceAddress(endpoint) &&
        Decode(keys.P256dh) is { Length: PublicKeyLength } and [UncompressedPoint, ..] &&
        Decode(keys.Auth) is { Length: AuthSecretLength };

    private static bool IsPushServiceAddress(string endpoint) =>
        Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort &&
        PushServices.Any(service => service.StartsWith('.')
            ? uri.Host.EndsWith(service, StringComparison.OrdinalIgnoreCase)
            : uri.Host.Equals(service, StringComparison.OrdinalIgnoreCase));

    private static byte[]? Decode(string? value)
    {
        try
        {
            return value is null ? null : Base64Url.DecodeFromChars(value);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
