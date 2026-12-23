using CrippledToe.Alerts;
using CrippledToe.Alerts.Push;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace CrippledToe.Api;

internal static class AlertEndpoints
{
    public static IEndpointRouteBuilder MapAlertEndpoints(this IEndpointRouteBuilder app)
    {
        var alerts = app.MapGroup("/api/alerts");

        alerts.MapGet("", (IAlertService service) => service.List())
            .WithName("ListAlerts")
            .WithSummary("Every price alert, newest first: armed ones and ones that fired (with when and at what price).");

        alerts.MapPost("", (NewPriceAlert body, IAlertService service, CancellationToken ct) => OrProblemAsync(async () =>
            {
                var alert = await service.CreateAsync(body, ct).ConfigureAwait(false);
                return Results.Created($"/api/alerts/{alert.Id}", alert);
            }))
            .WithName("CreateAlert")
            .WithSummary("Creates an armed alert. Refused when the price is already past the target.");

        alerts.MapPut("/{id:guid}", (Guid id, AlertSwitch body, IAlertService service, CancellationToken ct) => OrProblemAsync(async () =>
                await service.SwitchAsync(id, body.Enabled, ct).ConfigureAwait(false) is { } alert ? Results.Ok(alert) : Results.NotFound()))
            .WithName("SwitchAlert")
            .WithSummary("Switches an alert on (re-arming one that fired) or off. Refused when the price is still past the target.");

        alerts.MapDelete("/{id:guid}", (Guid id, IAlertService service) =>
                service.Delete(id) ? Results.NoContent() : Results.NotFound())
            .WithName("DeleteAlert");

        var push = app.MapGroup("/api/push");

        push.MapGet("", (IOptions<FcmOptions> fcm, IWebPushKeys webKeys) => new PushStatus(fcm.Value.IsConfigured, webKeys.PublicKey))
            .WithName("GetPushStatus")
            .WithSummary("Whether push to phones is set up (FCM), and the public key web apps subscribe with.");

        push.MapPut("/devices", (DeviceRegistration body, IDeviceRegistry devices) =>
            {
                try
                {
                    devices.Register(body);
                    return Results.NoContent();
                }
                catch (ArgumentException ex)
                {
                    return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
                }
            })
            .WithName("RegisterPushDevice")
            .WithSummary("Registers a phone's FCM token or a web app's push subscription, so fired alerts reach it.");

        push.MapDelete("/devices", ([FromBody] DeviceRegistration body, IDeviceRegistry devices) =>
                devices.Remove(body.Token) ? Results.NoContent() : Results.NotFound())
            .WithName("UnregisterPushDevice");

        return app;
    }

    private static async Task<IResult> OrProblemAsync(Func<Task<IResult>> handle)
    {
        try
        {
            return await handle().ConfigureAwait(false);
        }
        catch (AlertRequestException ex)
        {
            return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }
}

internal sealed record PushStatus(bool Configured, string WebPushKey);

/// <summary>Tells every open app that an alert fired, so desktop users (no FCM there) see it too.</summary>
internal sealed class HubAlertNotifier(IHubContext<PriceHub, IPriceClient> hub) : IAlertNotifier
{
    public Task NotifyAsync(PriceAlert alert, CancellationToken ct) => hub.Clients.All.AlertTriggered(alert);
}
