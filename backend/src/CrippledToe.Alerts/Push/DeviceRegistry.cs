using CrippledToe.Core.Storage;

namespace CrippledToe.Alerts.Push;

/// <summary>
/// A device that wants push notifications. <see cref="Token"/> is an FCM registration token, or for a web app
/// (which has <see cref="WebKeys"/>) its address at the browser's push service.
/// </summary>
public sealed record PushDevice(string Token, string Platform, DateTimeOffset RegisteredAt, WebPushClientKeys? WebKeys = null);

/// <summary>What the app sends to (un)register for push.</summary>
public sealed record DeviceRegistration(string Token, string? Platform, WebPushClientKeys? WebKeys = null);

/// <summary>The user's devices that get push notifications.</summary>
public interface IDeviceRegistry
{
    IReadOnlyList<PushDevice> All();

    /// <exception cref="ArgumentException">The token is empty or too long, or the web subscription isn't a real one.</exception>
    void Register(DeviceRegistration device);

    bool Remove(string token);
}

internal sealed class DeviceRegistry(IValueStore store, TimeProvider clock) : IDeviceRegistry
{
    public const string StoreName = "push-devices";
    private const int MaxDevices = 20;
    private const int MaxTokenLength = 4096;
    private const int MaxPlatformLength = 20;

    private readonly IStoredValue<List<PushDevice>> _devices = store.Open<List<PushDevice>>(StoreName, () => []);

    public IReadOnlyList<PushDevice> All() => _devices.Read();

    public void Register(DeviceRegistration device)
    {
        var token = device.Token?.Trim() ?? "";
        if (token.Length is 0 or > MaxTokenLength) throw new ArgumentException("That is not a push token.", nameof(device));
        if (device.WebKeys is { } webKeys && !WebPushSubscription.IsValid(token, webKeys))
        {
            throw new ArgumentException("That is not a push subscription from a browser.", nameof(device));
        }
        var platform = device.Platform?.Trim() is { Length: > 0 } given ? given[..Math.Min(given.Length, MaxPlatformLength)] : "unknown";

        _devices.Update(all =>
        {
            // Newest first; the oldest drop off so a reinstalled app can't grow the list forever.
            List<PushDevice> kept = [new(token, platform, clock.GetUtcNow(), device.WebKeys), .. all.Where(d => d.Token != token)];
            return kept.Take(MaxDevices).ToList();
        });
    }

    public bool Remove(string token) => _devices.Update(all =>
    {
        var kept = all.Where(d => d.Token != token).ToList();
        return (kept, kept.Count != all.Count);
    });
}
