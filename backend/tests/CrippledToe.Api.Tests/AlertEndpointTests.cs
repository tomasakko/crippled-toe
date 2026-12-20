using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Channels;
using CrippledToe.Alerts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace CrippledToe.Api.Tests;

public sealed class AlertEndpointTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly Uri Alerts = new("/api/alerts", UriKind.Relative);

    [Fact]
    public async Task Alerts_can_be_created_listed_switched_and_deleted()
    {
        await using var app = TestApps.Simulated(factory);
        using var client = app.CreateClient();

        var created = await client.PostAsJsonAsync(Alerts, new { symbol = "btc", direction = "above", targetEur = 90_000 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var alert = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var id = alert.RootElement.GetProperty("id").GetString();
        Assert.Equal("BTC", alert.RootElement.GetProperty("symbol").GetString());
        Assert.Equal("above", alert.RootElement.GetProperty("direction").GetString());

        using var list = JsonDocument.Parse(await client.GetStringAsync(Alerts));
        Assert.Equal(id, list.RootElement[0].GetProperty("id").GetString());

        var off = await client.PutAsJsonAsync(new Uri($"/api/alerts/{id}", UriKind.Relative), new { enabled = false });
        Assert.Equal(HttpStatusCode.OK, off.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(new Uri($"/api/alerts/{id}", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync(new Uri($"/api/alerts/{id}", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task An_alert_the_price_already_passed_is_refused_with_a_reason()
    {
        await using var app = TestApps.Simulated(factory);
        using var client = app.CreateClient();

        var response = await client.PostAsJsonAsync(Alerts, new { symbol = "BTC", direction = "above", targetEur = 70_000 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("already above", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Push_is_off_until_fcm_is_set_up()
    {
        await using var app = TestApps.Simulated(factory);
        using var client = app.CreateClient();

        using var status = JsonDocument.Parse(await client.GetStringAsync(new Uri("/api/push", UriKind.Relative)));

        Assert.False(status.RootElement.GetProperty("configured").GetBoolean());
        var register = await client.PutAsJsonAsync(new Uri("/api/push/devices", UriKind.Relative), new { token = "abc", platform = "android" });
        Assert.Equal(HttpStatusCode.NoContent, register.StatusCode);
    }

    [Fact]
    public async Task Fired_alerts_reach_the_open_app_over_signalr()
    {
        await using var app = TestApps.Simulated(factory);
        await using var hub = TestApps.ConnectHub(app);
        var fired = Channel.CreateUnbounded<PriceAlert>();
        hub.On<PriceAlert>(nameof(IPriceClient.AlertTriggered), a => fired.Writer.TryWrite(a));
        await hub.StartAsync();
        var alert = new PriceAlert(Guid.NewGuid(), "BTC", AlertDirection.Above, 81_000m, false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, 81_010m);

        foreach (var notifier in app.Services.GetServices<IAlertNotifier>())
        {
            await notifier.NotifyAsync(alert, CancellationToken.None);
        }

        var received = await fired.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(alert.Id, received.Id);
        Assert.Equal(81_010m, received.TriggeredPriceEur);
    }
}
