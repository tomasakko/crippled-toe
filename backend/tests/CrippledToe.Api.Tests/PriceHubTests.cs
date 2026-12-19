using System.Threading.Channels;
using CrippledToe.Portfolio.Exchanges;
using CrippledToe.Portfolio.Live;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace CrippledToe.Api.Tests;

public sealed class PriceHubTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);
    private static readonly string[] Bitcoin = ["btc"];
    private static readonly string[] NotATicker = ["<script>"];

    [Fact]
    public async Task Watching_coins_streams_their_simulated_prices()
    {
        await using var app = SimulatedApp();
        await using var hub = Connect(app);
        var ticks = Channel.CreateUnbounded<PriceTick>();
        hub.On<PriceTick>(nameof(IPriceClient.PriceChanged), t => ticks.Writer.TryWrite(t));
        await hub.StartAsync();

        await hub.InvokeAsync<IReadOnlyList<PriceTick>>(nameof(PriceHub.Watch), Bitcoin);

        var tick = await ticks.Reader.ReadAsync().AsTask().WaitAsync(Wait);
        Assert.Equal("BTC", tick.Symbol);
        Assert.InRange(tick.PriceEur, 80_000m * 0.99m, 80_000m * 1.01m);
    }

    [Fact]
    public async Task Watching_something_that_is_not_a_ticker_is_refused()
    {
        await using var app = SimulatedApp();
        await using var hub = Connect(app);
        await hub.StartAsync();

        var error = await Assert.ThrowsAsync<HubException>(() =>
            hub.InvokeAsync<IReadOnlyList<PriceTick>>(nameof(PriceHub.Watch), NotATicker));
        Assert.Contains("not a coin ticker", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Demo_wallet_shows_sample_coins_at_market_prices()
    {
        await using var app = SimulatedApp().WithWebHostBuilder(b => b
            .UseSetting("Exchanges:Demo:Enabled", "true")
            .UseSetting("Exchanges:Bitvavo:ApiKey", "")
            .UseSetting("Exchanges:DataDirectory", Directory.CreateTempSubdirectory("crippled-toe-demo-").FullName));
        using var client = app.CreateClient();

        using var doc = System.Text.Json.JsonDocument.Parse(await client.GetStringAsync(new Uri("/api/portfolio", UriKind.Relative)));

        var exchanges = doc.RootElement.GetProperty("exchanges").EnumerateArray().ToList();
        Assert.Contains(exchanges, e => e.GetProperty("id").GetString() == "demo" && e.GetProperty("state").GetString() == "connected");
        var symbols = doc.RootElement.GetProperty("holdings").EnumerateArray().Select(h => h.GetProperty("symbol").GetString()).ToList();
        Assert.Contains("BTC", symbols);
        Assert.Equal(42.5m, doc.RootElement.GetProperty("cashEur").GetDecimal());
    }

    private WebApplicationFactory<Program> SimulatedApp() => factory.WithWebHostBuilder(b => b
        .UseSetting("LivePrices:Source", "Simulated")
        .UseSetting("LivePrices:SimulatedInterval", "00:00:00.050")
        .ConfigureTestServices(s => s.AddSingleton<IPriceSource, FixedPrices>()));

    private static HubConnection Connect(WebApplicationFactory<Program> app) => new HubConnectionBuilder()
        .WithUrl(new Uri(app.Server.BaseAddress, PriceHub.Path), o =>
        {
            o.HttpMessageHandlerFactory = _ => app.Server.CreateHandler();
            o.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
        })
        .Build();

    private sealed class FixedPrices : IPriceSource
    {
        public Task<IReadOnlyDictionary<string, CoinQuote>> GetQuotesAsync(IReadOnlyCollection<string> symbols, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<string, CoinQuote>>(
                symbols.ToDictionary(s => s, s => new CoinQuote(s, s, 80_000m, 2m, null, null)));
    }
}
