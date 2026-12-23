using CrippledToe.Alerts.Push;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace CrippledToe.Alerts.Tests;

public sealed class AlertTests
{
    private readonly FakePrices _prices = new() { Now = { ["SOL"] = 147m, ["BTC"] = 83_000m } };
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero));
    private readonly Core.Storage.IValueStore _storage = TestStorage.TempDirectory();

    private AlertService Service() => new(_prices, _storage, _clock);

    [Fact]
    public async Task Created_alert_is_armed_and_saved_to_disk()
    {
        var alert = await Service().CreateAsync(new NewPriceAlert(" sol ", AlertDirection.Above, 160m));

        Assert.Equal("SOL", alert.Symbol);
        Assert.True(alert.Enabled);
        var reloaded = Assert.Single(Service().List()); // a new service reads the file again
        Assert.Equal(alert, reloaded);
    }

    [Theory]
    [InlineData("not a coin", AlertDirection.Above, 10)]
    [InlineData("SOL", AlertDirection.Above, 0)]
    [InlineData("SOL", AlertDirection.Above, 140)] // already above
    [InlineData("SOL", AlertDirection.Below, 150)] // already below
    [InlineData("NOPE", AlertDirection.Above, 10)] // no euro market
    public async Task Invalid_alerts_are_refused_with_a_reason(string symbol, AlertDirection direction, decimal target)
    {
        var ex = await Assert.ThrowsAsync<AlertRequestException>(() => Service().CreateAsync(new NewPriceAlert(symbol, direction, target)));

        Assert.False(string.IsNullOrWhiteSpace(ex.Message));
        Assert.Empty(Service().List());
    }

    [Fact]
    public async Task Alert_is_still_saved_when_prices_are_down()
    {
        _prices.Down = true;

        await Service().CreateAsync(new NewPriceAlert("SOL", AlertDirection.Above, 100m));

        Assert.Single(Service().List());
    }

    [Fact]
    public async Task Monitor_fires_once_when_the_price_crosses_then_switching_on_rearms()
    {
        var service = Service();
        var alert = await service.CreateAsync(new NewPriceAlert("SOL", AlertDirection.Above, 160m));
        await service.CreateAsync(new NewPriceAlert("BTC", AlertDirection.Below, 78_000m));
        var notifier = new RecordingNotifier();
        var monitor = new AlertMonitor(service, _prices, [notifier], Options.Create(new AlertOptions()), NullLogger<AlertMonitor>.Instance);

        await monitor.CheckAsync(CancellationToken.None);
        Assert.Equal(["BTC", "SOL"], _prices.Watched.Order());
        Assert.Empty(notifier.Fired);

        _prices.Now["SOL"] = 161.5m;
        await monitor.CheckAsync(CancellationToken.None);
        await monitor.CheckAsync(CancellationToken.None);

        var fired = Assert.Single(notifier.Fired);
        Assert.Equal(alert.Id, fired.Id);
        Assert.False(fired.Enabled);
        Assert.Equal(161.5m, fired.TriggeredPriceEur);
        Assert.Equal(_clock.GetUtcNow(), fired.TriggeredAt);
        Assert.Equal(["BTC"], _prices.Watched);

        var refused = await Assert.ThrowsAsync<AlertRequestException>(() => service.SwitchAsync(alert.Id, enabled: true));
        Assert.Contains("already above €160 (now €161.5)", refused.Message, StringComparison.Ordinal);

        _prices.Now["SOL"] = 158m;
        var rearmed = await service.SwitchAsync(alert.Id, enabled: true);
        Assert.NotNull(rearmed);
        Assert.True(rearmed.Enabled);
        Assert.Null(rearmed.TriggeredAt);
    }

    [Fact]
    public async Task A_failing_notifier_does_not_stop_the_others()
    {
        var service = Service();
        await service.CreateAsync(new NewPriceAlert("SOL", AlertDirection.Above, 150m));
        var notifier = new RecordingNotifier();
        var monitor = new AlertMonitor(service, _prices, [new BrokenNotifier(), notifier], Options.Create(new AlertOptions()), NullLogger<AlertMonitor>.Instance);

        _prices.Now["SOL"] = 151m;
        await monitor.CheckAsync(CancellationToken.None);

        Assert.Single(notifier.Fired);
    }

    [Fact]
    public async Task A_pass_that_cannot_save_does_not_stop_the_monitor()
    {
        var notifier = new RecordingNotifier();
        var monitor = new AlertMonitor(new BrokenAlerts(), _prices, [notifier], Options.Create(new AlertOptions()), NullLogger<AlertMonitor>.Instance);

        await monitor.TryCheckAsync(CancellationToken.None);

        Assert.Empty(notifier.Fired);
    }

    [Fact]
    public async Task Switched_off_and_deleted_alerts_are_not_watched()
    {
        var service = Service();
        var off = await service.CreateAsync(new NewPriceAlert("SOL", AlertDirection.Above, 150m));
        var gone = await service.CreateAsync(new NewPriceAlert("BTC", AlertDirection.Above, 90_000m));
        await service.SwitchAsync(off.Id, enabled: false);
        Assert.True(service.Delete(gone.Id));
        Assert.False(service.Delete(gone.Id));
        var notifier = new RecordingNotifier();
        var monitor = new AlertMonitor(service, _prices, [notifier], Options.Create(new AlertOptions()), NullLogger<AlertMonitor>.Instance);

        _prices.Now["SOL"] = 200m;
        await monitor.CheckAsync(CancellationToken.None);

        Assert.Empty(_prices.Watched);
        Assert.Empty(notifier.Fired);
    }

    [Fact]
    public void Device_registry_keeps_each_token_once_newest_first()
    {
        var devices = new DeviceRegistry(_storage, _clock);

        devices.Register(new DeviceRegistration("a", "android"));
        devices.Register(new DeviceRegistration("b", null));
        devices.Register(new DeviceRegistration("a", "android"));

        Assert.Equal(["a", "b"], devices.All().Select(d => d.Token));
        Assert.Equal("unknown", devices.All()[1].Platform);
        Assert.Throws<ArgumentException>(() => devices.Register(new DeviceRegistration(" ", "android")));
        Assert.True(devices.Remove("b"));
        Assert.Equal(["a"], new DeviceRegistry(_storage, _clock).All().Select(d => d.Token));
    }

    [Fact]
    public async Task Push_notifier_writes_a_readable_message()
    {
        var push = new RecordingPush();
        var alert = new PriceAlert(Guid.NewGuid(), "ADA", AlertDirection.Below, 0.42m, false, _clock.GetUtcNow(), _clock.GetUtcNow(), 0.419m);

        await new PushAlertNotifier(push).NotifyAsync(alert, CancellationToken.None);

        var message = Assert.Single(push.Sent);
        Assert.Equal("ADA is below €0.42", message.Title);
        Assert.StartsWith("ADA is now €0.419.", message.Body, StringComparison.Ordinal);
        Assert.Equal(alert.Id.ToString(), message.Data["alertId"]);
    }

    [Theory]
    [InlineData("0.00001234", "€0.00001234")]
    [InlineData("0.42", "€0.42")]
    [InlineData("83250.5", "€83,250.5")]
    public void Prices_keep_the_decimals_that_matter(string price, string expected) =>
        Assert.Equal(expected, EuroPrice.Format(decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture)));

    /// <summary>Storage that went down after the alerts were read.</summary>
    private sealed class BrokenAlerts : IAlertService
    {
        public IReadOnlyList<PriceAlert> List() => [new(Guid.NewGuid(), "SOL", AlertDirection.Above, 100m, true, DateTimeOffset.UnixEpoch)];

        public PriceAlert? MarkTriggered(Guid id, decimal priceEur) => throw new InvalidOperationException("The database is gone.");

        public Task<PriceAlert> CreateAsync(NewPriceAlert request, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<PriceAlert?> SwitchAsync(Guid id, bool enabled, CancellationToken ct = default) => throw new NotSupportedException();

        public bool Delete(Guid id) => throw new NotSupportedException();
    }

    private sealed class RecordingNotifier : IAlertNotifier
    {
        public List<PriceAlert> Fired { get; } = [];

        public Task NotifyAsync(PriceAlert alert, CancellationToken ct)
        {
            Fired.Add(alert);
            return Task.CompletedTask;
        }
    }

    private sealed class BrokenNotifier : IAlertNotifier
    {
        public Task NotifyAsync(PriceAlert alert, CancellationToken ct) => throw new HttpRequestException("FCM is down.");
    }

    private sealed class RecordingPush : IPushSender
    {
        public List<PushMessage> Sent { get; } = [];
        public bool IsConfigured => true;

        public Task SendAsync(PushMessage message, CancellationToken ct = default)
        {
            Sent.Add(message);
            return Task.CompletedTask;
        }
    }
}
