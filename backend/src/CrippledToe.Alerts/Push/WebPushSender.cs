using System.Net;
using System.Text.Json;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CrippledToe.Alerts.Push;

/// <summary>Web push settings, filled from <c>AllowedHosts</c>.</summary>
public sealed class WebPushOptions
{
    /// <summary>The backend's own web address; push services want to know who sends.</summary>
    public string Sender { get; set; } = "https://localhost";
}

/// <summary>Sends to web apps, such as the one on an iPad's Home Screen, through the browser maker's push service.</summary>
internal sealed partial class WebPushSender(
    IHttpClientFactory http,
    IDeviceRegistry devices,
    IWebPushKeys keys,
    IOptions<WebPushOptions> options,
    ILogger<WebPushSender> logger) : IPushSender
{
    public const string ClientName = "web-push";

    // An alert older than a day is no news any more.
    private static readonly TimeSpan KeepUndelivered = TimeSpan.FromDays(1);

    public async Task SendAsync(PushMessage message, CancellationToken ct = default)
    {
        var targets = devices.All().Where(d => d.WebKeys is not null).ToList();
        if (targets.Count == 0) return;

        using var authentication = new VapidAuthentication(keys.PublicKey, keys.PrivateKey) { Subject = options.Value.Sender };
        // Waiting out a "try later" would hold up the other alerts.
        var client = new PushServiceClient(http.CreateClient(ClientName)) { DefaultAuthentication = authentication, AutoRetryAfter = false };
        var push = new Lib.Net.Http.WebPush.PushMessage(JsonSerializer.Serialize(message, JsonSerializerOptions.Web))
        {
            Urgency = PushMessageUrgency.High,
            TimeToLive = (int)KeepUndelivered.TotalSeconds,
        };

        foreach (var device in targets)
        {
            try
            {
                await client.RequestPushMessageDeliveryAsync(ToSubscription(device), push, ct).ConfigureAwait(false);
            }
            catch (PushServiceClientException ex) when (ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            {
                devices.Remove(device.Token);
                LogDropped(logger, (int)ex.StatusCode);
            }
            catch (PushServiceClientException ex)
            {
                LogFailed(logger, (int)ex.StatusCode, ex.Body);
            }
            catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
            {
                // The other devices must still get the alert.
                LogUnreachable(logger, ex);
            }
        }
    }

    private static PushSubscription ToSubscription(PushDevice device)
    {
        var subscription = new PushSubscription { Endpoint = device.Token };
        subscription.SetKey(PushEncryptionKeyName.P256DH, device.WebKeys!.P256dh);
        subscription.SetKey(PushEncryptionKeyName.Auth, device.WebKeys.Auth);
        return subscription;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Removed a web app that no longer takes pushes (HTTP {Status}).")]
    private static partial void LogDropped(ILogger logger, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The push service could not be reached for one web app.")]
    private static partial void LogUnreachable(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The push service did not take a message (HTTP {Status}): {Reason}")]
    private static partial void LogFailed(ILogger logger, int status, string? reason);
}
