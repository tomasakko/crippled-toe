using CrippledToe.Core;
using Microsoft.Extensions.Options;

namespace CrippledToe.Alerts.Push;

/// <summary>A phone that wants push notifications: its FCM registration token.</summary>
public sealed record PushDevice(string Token, string Platform, DateTimeOffset RegisteredAt);

/// <summary>What the app sends to (un)register for push.</summary>
public sealed record DeviceRegistration(string Token, string? Platform);

/// <summary>The FCM tokens of the user's devices.</summary>
public interface IDeviceRegistry
{
    IReadOnlyList<PushDevice> All();

    /// <exception cref="ArgumentException">The token is empty or too long.</exception>
    void Register(DeviceRegistration device);

    bool Remove(string token);
}

internal sealed class DeviceRegistry(IOptions<StorageOptions> storage, TimeProvider clock) : IDeviceRegistry
{
    public const string FileName = "push-devices.json";
    private const int MaxDevices = 20;
    private const int MaxTokenLength = 4096;
    private const int MaxPlatformLength = 20;

    private readonly JsonFile<List<PushDevice>> _file = new(storage.Value.PathFor(FileName), () => []);

    public IReadOnlyList<PushDevice> All() => _file.Read();

    public void Register(DeviceRegistration device)
    {
        var token = device.Token?.Trim() ?? "";
        if (token.Length is 0 or > MaxTokenLength) throw new ArgumentException("That is not a push token.", nameof(device));
        var platform = device.Platform?.Trim() is { Length: > 0 } given ? given[..Math.Min(given.Length, MaxPlatformLength)] : "unknown";

        _file.Update(all =>
        {
            // Newest first; the oldest drop off so a reinstalled app can't grow the list forever.
            List<PushDevice> kept = [new(token, platform, clock.GetUtcNow()), .. all.Where(d => d.Token != token)];
            return kept.Take(MaxDevices).ToList();
        });
    }

    public bool Remove(string token) => _file.Update(all =>
    {
        var kept = all.Where(d => d.Token != token).ToList();
        return (kept, kept.Count != all.Count);
    });
}
