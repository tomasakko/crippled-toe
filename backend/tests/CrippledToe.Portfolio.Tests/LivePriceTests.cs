using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using CrippledToe.Portfolio.Live;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CrippledToe.Portfolio.Tests;

public sealed class LivePriceTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Watch_list_is_the_union_of_all_watchers_and_signals_changes()
    {
        var list = new WatchList();
        var changed = list.WaitForChangeAsync(CancellationToken.None);

        list.Set("a", new HashSet<string> { "BTC", "ETH" });
        list.Set("b", new HashSet<string> { "ETH", "SOL" });

        await changed.WaitAsync(Wait);
        Assert.Equal(["BTC", "ETH", "SOL"], list.Symbols.Order());

        var next = list.WaitForChangeAsync(CancellationToken.None);
        list.Set("b", new HashSet<string> { "SOL", "ETH" }); // same set: no change
        Assert.False(next.IsCompleted);
        list.Remove("a");
        await next.WaitAsync(Wait);
        Assert.Equal(["ETH", "SOL"], list.Symbols.Order());
    }

    [Theory]
    [InlineData("btc<script>")]
    [InlineData("")]
    [InlineData("WAYTOOLONGTICKER1")]
    public void Watch_refuses_anything_that_is_not_a_ticker(string symbol)
    {
        var service = Service(new FakeFeed());

        Assert.Throws<ArgumentException>(() => service.Watch("a", [symbol]));
    }

    [Fact]
    public void Watch_refuses_too_many_coins()
    {
        var service = Service(new FakeFeed());

        Assert.Throws<ArgumentException>(() => service.Watch("a", [.. Enumerable.Range(0, 51).Select(i => $"C{i}")]));
    }

    [Fact]
    public async Task Service_passes_on_changed_prices_only_and_remembers_the_latest()
    {
        var feed = new FakeFeed();
        var service = Service(feed);
        await service.StartAsync(CancellationToken.None);
        Assert.Empty(service.Watch("a", ["btc"]).Latest);

        await feed.Ticks.Writer.WriteAsync(Tick("BTC", 83_000m));
        await feed.Ticks.Writer.WriteAsync(Tick("BTC", 83_000m));
        await feed.Ticks.Writer.WriteAsync(Tick("BTC", 83_100m));

        Assert.Equal(83_000m, (await service.Changes.ReadAsync().AsTask().WaitAsync(Wait)).PriceEur);
        Assert.Equal(83_100m, (await service.Changes.ReadAsync().AsTask().WaitAsync(Wait)).PriceEur);
        var again = service.Watch("b", ["BTC"]);
        Assert.Equal(["BTC"], again.Symbols);
        Assert.Equal(83_100m, Assert.Single(again.Latest).PriceEur);
        await service.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task A_coin_nobody_watches_any_more_has_no_latest_price()
    {
        var feed = new FakeFeed();
        var service = Service(feed);
        await service.StartAsync(CancellationToken.None);
        service.Watch("a", ["BTC", "ETH"]);
        await feed.Ticks.Writer.WriteAsync(Tick("BTC", 83_000m));
        await service.Changes.ReadAsync().AsTask().WaitAsync(Wait);

        service.Watch("a", ["ETH"]);
        await feed.Ticks.Writer.WriteAsync(Tick("BTC", 84_000m)); // still on its way when it was dropped
        await feed.Ticks.Writer.WriteAsync(Tick("ETH", 3_100m));

        Assert.Equal("ETH", (await service.Changes.ReadAsync().AsTask().WaitAsync(Wait)).Symbol);
        Assert.Null(service.Latest("BTC"));
        Assert.Empty(service.Watch("a", ["BTC"]).Latest);
        await service.StopAsync(CancellationToken.None);
    }

    [Fact]
    public void Ticker_events_are_parsed_as_object_or_array_and_other_events_ignored()
    {
        var one = """{"event":"ticker24h","data":{"market":"BTC-EUR","timestamp":1766059200000,"open":"80000","last":"84000"}}""";
        var many = """{"event":"ticker24h","data":[{"market":"ETH-EUR","last":"3100","open":null},{"market":"BTC-USDC","last":"1"},{"market":"KAS-EUR","last":null}]}""";

        var btc = Assert.Single(BitvavoTickerFeed.ParseTicks(Encoding.UTF8.GetBytes(one), FakeBitvavo.Now));
        var eth = Assert.Single(BitvavoTickerFeed.ParseTicks(Encoding.UTF8.GetBytes(many), FakeBitvavo.Now));

        Assert.Equal(("BTC", 84000m, 5m), (btc.Symbol, btc.PriceEur, btc.Change1DPercent));
        Assert.Equal(("ETH", 3100m, (decimal?)null), (eth.Symbol, eth.PriceEur, eth.Change1DPercent));
        var textTime = """{"event":"ticker24h","data":{"market":"BTC-EUR","timestamp":"1766059200000","last":"84000"}}""";
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1766059200000),
            Assert.Single(BitvavoTickerFeed.ParseTicks(Encoding.UTF8.GetBytes(textTime), FakeBitvavo.Now)).At);
        Assert.Empty(BitvavoTickerFeed.ParseTicks("""{"event":"subscribed","subscriptions":{}}"""u8.ToArray(), FakeBitvavo.Now));
    }

    [Fact]
    public async Task Bitvavo_feed_subscribes_follows_the_watch_list_and_reconnects()
    {
        await using var server = await FakeExchangeSocket.StartAsync();
        var feed = new BitvavoTickerFeed(
            Options.Create(new LivePriceOptions
            {
                BitvavoWebSocketUrl = server.Url,
                MaxReconnectDelay = TimeSpan.FromMilliseconds(50),
                IdleTimeout = TimeSpan.FromSeconds(2), // long enough for a slow CI runner between steps
            }),
            TimeProvider.System,
            NullLogger<BitvavoTickerFeed>.Instance);
        var list = new WatchList();
        var ticks = Channel.CreateUnbounded<PriceTick>();
        using var stop = new CancellationTokenSource();
        var running = feed.RunAsync(list, t => ticks.Writer.WriteAsync(t), stop.Token);

        list.Set("app", new HashSet<string> { "BTC" });
        Assert.Equal("""subscribe:BTC-EUR""", await server.NextMessageAsync());
        await server.SendTickerAsync("BTC-EUR", "84000");
        Assert.Equal(84000m, (await ticks.Reader.ReadAsync().AsTask().WaitAsync(Wait)).PriceEur);

        list.Set("app", new HashSet<string> { "BTC", "ETH", "SOL" }); // one message each, so an unlisted coin fails alone
        var added = new[] { await server.NextMessageAsync(), await server.NextMessageAsync() };
        Assert.Equal(["subscribe:ETH-EUR", "subscribe:SOL-EUR"], added.Order());
        list.Set("app", new HashSet<string> { "BTC" });
        await server.NextMessageAsync();
        await server.NextMessageAsync();

        list.Set("app", new HashSet<string> { "ETH" });
        Assert.Equal("""subscribe:ETH-EUR""", await server.NextMessageAsync());
        Assert.Equal("""unsubscribe:BTC-EUR""", await server.NextMessageAsync());

        server.GoSilent(); // a connection that died without closing
        Assert.Equal("""subscribe:ETH-EUR""", await server.NextMessageAsync()); // after the reconnect

        await stop.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
    }

    [Fact]
    public async Task Coins_bitvavo_does_not_sell_are_watched_on_kraken()
    {
        await using var bitvavo = await FakeExchangeSocket.StartAsync();
        await using var kraken = await FakeExchangeSocket.StartAsync();
        var market = new FakeBitvavoHandler().On("ticker/24h", """[{"market":"BTC-EUR","open":"1","last":"1"}]""");
        await using var sp = FakeBitvavo.Services(market, withKey: false);
        var options = Options.Create(new LivePriceOptions { BitvavoWebSocketUrl = bitvavo.Url, KrakenWebSocketUrl = kraken.Url });
        var feed = new ExchangeTickerFeed(
            new BitvavoTickerFeed(options, TimeProvider.System, NullLogger<BitvavoTickerFeed>.Instance),
            new KrakenTickerFeed(options, TimeProvider.System, NullLogger<KrakenTickerFeed>.Instance),
            sp.GetRequiredService<CrippledToe.Portfolio.Bitvavo.BitvavoPriceSource>(),
            TimeProvider.System);
        var list = new WatchList();
        using var stop = new CancellationTokenSource();
        var running = feed.RunAsync(list, _ => ValueTask.CompletedTask, stop.Token);

        list.Set("app", new HashSet<string> { "BTC", "XMR" });

        Assert.Equal("subscribe:BTC-EUR", await bitvavo.NextMessageAsync());
        Assert.Equal("subscribe:XMR/EUR", await kraken.NextMessageAsync());

        list.Set("app", new HashSet<string> { "BTC", "ZEC", "XMR" });
        Assert.Equal("subscribe:ZEC/EUR", await kraken.NextMessageAsync());

        list.Remove("app");
        await stop.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
    }

    private static PriceTick Tick(string symbol, decimal price) => new(symbol, price, null, FakeBitvavo.Now);

    private static LivePriceService Service(ITickerFeed feed) => new(feed, Options.Create(new LivePriceOptions()));

    private sealed class FakeFeed : ITickerFeed
    {
        public Channel<PriceTick> Ticks { get; } = Channel.CreateUnbounded<PriceTick>();

        public async Task RunAsync(WatchList watchList, Func<PriceTick, ValueTask> onTick, CancellationToken ct)
        {
            await foreach (var tick in Ticks.Reader.ReadAllAsync(ct)) await onTick(tick);
        }
    }

    /// <summary>A WebSocket server on localhost, for Bitvavo or Kraken, that records subscribe messages as "action:MARKET,MARKET".</summary>
    private sealed class FakeExchangeSocket : IAsyncDisposable
    {
        private readonly WebApplication _app;
        private readonly Channel<string> _messages = Channel.CreateUnbounded<string>();
        private WebSocket? _socket;

        private FakeExchangeSocket(WebApplication app) => _app = app;

        public Uri Url { get; private set; } = null!;

        public static async Task<FakeExchangeSocket> StartAsync()
        {
            var builder = WebApplication.CreateSlimBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            var app = builder.Build();
            var server = new FakeExchangeSocket(app);
            app.UseWebSockets();
            app.Map("/v2/", server.HandleAsync);
            await app.StartAsync();
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
            server.Url = new Uri(address.Replace("http://", "ws://", StringComparison.Ordinal) + "/v2/");
            return server;
        }

        public async Task<string> NextMessageAsync() => await _messages.Reader.ReadAsync().AsTask().WaitAsync(Wait);

        public Task SendTickerAsync(string market, string last) => _socket!.SendAsync(
            Encoding.UTF8.GetBytes($$"""{"event":"ticker24h","data":[{"market":"{{market}}","last":"{{last}}"}]}"""),
            WebSocketMessageType.Text, true, CancellationToken.None);

        /// <summary>Stops answering without closing, like a connection that died on the way.</summary>
        public void GoSilent() => _socket = null;

        private async Task HandleAsync(HttpContext context)
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
                return;
            }
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            _socket = socket;
            var buffer = new byte[4096];
            try
            {
                while (socket.State == WebSocketState.Open)
                {
                    var result = await socket.ReceiveAsync(buffer, context.RequestAborted);
                    if (result.MessageType == WebSocketMessageType.Close) return;
                    using var doc = JsonDocument.Parse(buffer.AsMemory(0, result.Count));
                    var isKraken = doc.RootElement.TryGetProperty("method", out var action);
                    if (!isKraken) action = doc.RootElement.GetProperty("action");
                    var markets = (isKraken ? doc.RootElement.GetProperty("params").GetProperty("symbol") : doc.RootElement.GetProperty("channels")[0].GetProperty("markets"))
                        .EnumerateArray().Select(m => m.GetString());
                    await _messages.Writer.WriteAsync($"{action}:{string.Join(',', markets)}");
                }
            }
            catch (WebSocketException)
            {
                // The client gave up on this connection.
            }
        }

        public async ValueTask DisposeAsync()
        {
            _socket?.Abort();
            using var quick = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            await _app.StopAsync(quick.Token);
            await _app.DisposeAsync();
        }
    }
}
