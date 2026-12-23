using System.Buffers.Text;
using System.Security.Cryptography;
using CrippledToe.Core.Storage;
using Microsoft.AspNetCore.DataProtection;

namespace CrippledToe.Alerts.Push;

/// <summary>The key pair (VAPID) that tells browsers' push services which backend is sending.</summary>
public interface IWebPushKeys
{
    /// <summary>Browsers need this to subscribe. Not a secret.</summary>
    string PublicKey { get; }

    string PrivateKey { get; }
}

/// <summary>Made on first use and kept, so web push needs no setup. The private key is stored encrypted.</summary>
internal sealed class WebPushKeys(IDataProtectionProvider protection, IValueStore store) : IWebPushKeys
{
    public const string StoreName = "web-push-keys";

    private readonly Lazy<KeyPair> _keys = new(() => LoadOrCreate(
        protection.CreateProtector("CrippledToe.WebPushKeys.v1"),
        store.Open<StoredKeys?>(StoreName, () => null)));

    public string PublicKey => _keys.Value.Public;

    public string PrivateKey => _keys.Value.Private;

    private static KeyPair LoadOrCreate(IDataProtector protector, IStoredValue<StoredKeys?> stored)
    {
        if (stored.Read() is { } kept)
        {
            try
            {
                return new KeyPair(kept.PublicKey, protector.Unprotect(kept.ProtectedPrivateKey));
            }
            catch (CryptographicException)
            {
                // Restored from another machine's backup: make new keys; the apps subscribe again by themselves.
            }
        }

        var created = CreateKeyPair();
        stored.Update(_ => new StoredKeys(created.Public, protector.Protect(created.Private)));
        return created;
    }

    private static KeyPair CreateKeyPair()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var parameters = key.ExportParameters(includePrivateParameters: true);
        byte[] point = [WebPushSubscription.UncompressedPoint, .. parameters.Q.X!, .. parameters.Q.Y!];
        return new KeyPair(Base64Url.EncodeToString(point), Base64Url.EncodeToString(parameters.D!));
    }

    private sealed record KeyPair(string Public, string Private);

    internal sealed record StoredKeys(string PublicKey, string ProtectedPrivateKey);
}
