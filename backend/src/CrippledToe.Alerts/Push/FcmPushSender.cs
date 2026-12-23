using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CrippledToe.Alerts.Push;

/// <summary>A notification for every registered device.</summary>
public sealed record PushMessage(string Title, string Body, IReadOnlyDictionary<string, string> Data);

public interface IPushSender
{
    bool IsConfigured { get; }

    /// <summary>Sends to every registered device; tokens FCM no longer knows are removed.</summary>
    Task SendAsync(PushMessage message, CancellationToken ct = default);
}

/// <summary>Sends through the FCM HTTP v1 API with a service account (free on Firebase's Spark plan).</summary>
internal sealed partial class FcmPushSender(
    IHttpClientFactory http,
    IDeviceRegistry devices,
    IOptions<FcmOptions> options,
    ILogger<FcmPushSender> logger) : IPushSender
{
    public const string ClientName = "fcm";
    private const string Scope = "https://www.googleapis.com/auth/firebase.messaging";

    private readonly Lazy<ITokenAccess> _credential = new(() =>
        CredentialFactory.FromFile<ServiceAccountCredential>(options.Value.CredentialsFile!).ToGoogleCredential().CreateScoped(Scope));

    public bool IsConfigured => options.Value.IsConfigured;

    public async Task SendAsync(PushMessage message, CancellationToken ct = default)
    {
        if (!IsConfigured) return;
        var targets = devices.All();
        if (targets.Count == 0) return;

        var accessToken = await _credential.Value.GetAccessTokenForRequestAsync(cancellationToken: ct).ConfigureAwait(false);
        var url = new Uri($"https://fcm.googleapis.com/v1/projects/{Uri.EscapeDataString(options.Value.ProjectId!)}/messages:send");
        var client = http.CreateClient(ClientName);

        foreach (var device in targets)
        {
            try
            {
                await SendToAsync(client, url, accessToken, device, message, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
            {
                // The other phones must still get the alert.
                LogUnreachable(logger, ex);
            }
        }
    }

    private async Task SendToAsync(
        HttpClient client, Uri url, string accessToken, PushDevice device, PushMessage message, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(new
            {
                message = new
                {
                    token = device.Token,
                    notification = new { title = message.Title, body = message.Body },
                    data = message.Data,
                    android = new { priority = "high", notification = new { channel_id = "price_alerts" } },
                },
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await client.SendAsync(request, ct).ConfigureAwait(false);
        if (response.IsSuccessStatusCode) return;

        // 404 UNREGISTERED / 400 INVALID_ARGUMENT: the app was removed or the token is stale.
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
        {
            devices.Remove(device.Token);
            LogDropped(logger, device.Platform, (int)response.StatusCode);
        }
        else
        {
            LogFailed(logger, (int)response.StatusCode);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Removed a {Platform} push token FCM rejected (HTTP {Status}).")]
    private static partial void LogDropped(ILogger logger, string platform, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "FCM could not be reached for one device.")]
    private static partial void LogUnreachable(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "FCM did not take a push message (HTTP {Status}).")]
    private static partial void LogFailed(ILogger logger, int status);
}
