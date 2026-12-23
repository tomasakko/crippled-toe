using System.Buffers;
using System.Net.WebSockets;
using System.Text.Json;
using CrippledToe.Portfolio.Bitvavo;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CrippledToe.Portfolio.Live;

/// <summary>
/// Bitvavo's public WebSocket (no key): the <c>ticker24h</c> channel sends last price and 24h open
/// about once a second per market. Connects only while someone watches, follows the watch list with
/// subscribe/unsubscribe messages, and reconnects with a growing delay when the line drops.
/// </summary>
internal sealed partial class BitvavoTickerFeed(
    IOptions<LivePriceOptions> options,
    TimeProvider clock,
    ILogger<BitvavoTickerFeed> logger) : ITickerFeed
{
    private const string Channel = "ticker24h";
    private const string EuroMarketSuffix = "-EUR";
    private const int MaxMessageBytes = 1 << 20;
    private static readonly TimeSpan FirstReconnectDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan KeepAlive = TimeSpan.FromSeconds(15);

    public async Task RunAsync(WatchList watchList, Func<PriceTick, ValueTask> onTick, CancellationToken ct)
    {
        var delay = FirstReconnectDelay;
        while (!ct.IsCancellationRequested)
        {
            if (watchList.Symbols.Count == 0)
            {
                await watchList.WaitForChangeAsync(ct).ConfigureAwait(false);
                continue;
            }
            try
            {
                var receivedAny = await RunConnectionAsync(watchList, onTick, ct).ConfigureAwait(false);
                if (receivedAny) delay = FirstReconnectDelay;
            }
            catch (Exception ex) when (ex is WebSocketException or IOException or JsonException or TimeoutException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
            {
                LogDisconnected(logger, delay.TotalSeconds, ex.Message);
                await Task.Delay(delay, clock, ct).ConfigureAwait(false);
                delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, options.Value.MaxReconnectDelay.Ticks));
            }
        }
    }

    /// <summary>One connection, until nobody watches any more. True when at least one price came in.</summary>
    private async Task<bool> RunConnectionAsync(WatchList watchList, Func<PriceTick, ValueTask> onTick, CancellationToken ct)
    {
        using var socket = new ClientWebSocket();
        socket.Options.KeepAliveInterval = KeepAlive;
        socket.Options.KeepAliveTimeout = KeepAlive;
        await socket.ConnectAsync(options.Value.BitvavoWebSocketUrl, ct).ConfigureAwait(false);
        using var connection = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var receivedAny = false;
        var receiving = ReceiveAsync(socket, options.Value.IdleTimeout, clock, async tick =>
        {
            receivedAny = true;
            await onTick(tick).ConfigureAwait(false);
        }, connection.Token);

        var subscribed = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            while (true)
            {
                var wanted = watchList.Symbols;
                await SyncSubscriptionsAsync(socket, subscribed, wanted, connection.Token).ConfigureAwait(false);
                if (wanted.Count == 0)
                {
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "nothing to watch", ct).ConfigureAwait(false);
                    return receivedAny;
                }
                var changed = watchList.WaitForChangeAsync(connection.Token);
                if (await Task.WhenAny(receiving, changed).ConfigureAwait(false) == receiving)
                {
                    await receiving.ConfigureAwait(false); // rethrows what ended the connection
                    throw new WebSocketException(WebSocketError.ConnectionClosedPrematurely);
                }
            }
        }
        finally
        {
            await connection.CancelAsync().ConfigureAwait(false);
            try
            {
                await receiving.ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or WebSocketException or IOException or TimeoutException)
            {
                // The connection is being dropped anyway.
            }
        }
    }

    private static async Task SyncSubscriptionsAsync(ClientWebSocket socket, HashSet<string> subscribed, IReadOnlySet<string> wanted, CancellationToken ct)
    {
        var add = wanted.Except(subscribed).ToList();
        var remove = subscribed.Except(wanted).ToList();
        // One message per market, so a coin Bitvavo doesn't list can't get the others refused with it.
        foreach (var symbol in add) await SendAsync(socket, "subscribe", symbol, ct).ConfigureAwait(false);
        foreach (var symbol in remove) await SendAsync(socket, "unsubscribe", symbol, ct).ConfigureAwait(false);
        subscribed.UnionWith(add);
        subscribed.ExceptWith(remove);
    }

    private static Task SendAsync(ClientWebSocket socket, string action, string symbol, CancellationToken ct)
    {
        var message = new { action, channels = new[] { new { name = Channel, markets = new[] { $"{symbol}{EuroMarketSuffix}" } } } };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(message);
        return socket.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, ct);
    }

    private static async Task ReceiveAsync(
        ClientWebSocket socket, TimeSpan idleTimeout, TimeProvider clock, Func<PriceTick, ValueTask> onTick, CancellationToken ct)
    {
        var buffer = new ArrayBufferWriter<byte>();
        while (socket.State == WebSocketState.Open)
        {
            buffer.Clear();
            ValueWebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync(buffer.GetMemory(4096), ct).AsTask().WaitAsync(idleTimeout, ct).ConfigureAwait(false);
                buffer.Advance(result.Count);
                if (buffer.WrittenCount > MaxMessageBytes) throw new WebSocketException(WebSocketError.Faulted, "Message too large.");
            }
            while (!result.EndOfMessage);

            if (result.MessageType == WebSocketMessageType.Close) return;
            foreach (var tick in ParseTicks(buffer.WrittenMemory, clock.GetUtcNow())) await onTick(tick).ConfigureAwait(false);
        }
    }

    /// <summary>Prices in a <c>ticker24h</c> event; empty for other events (subscribed, errors).</summary>
    /// <param name="receivedAt">Used when an item has no timestamp.</param>
    internal static IReadOnlyList<PriceTick> ParseTicks(ReadOnlyMemory<byte> json, DateTimeOffset receivedAt)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("event", out var name) || BitvavoClient.ReadText(name) != Channel
            || !root.TryGetProperty("data", out var data))
        {
            return [];
        }
        // The docs show one object; the live API sends an array of them.
        var items = data.ValueKind == JsonValueKind.Array ? data.EnumerateArray().ToList() : [data];
        return [.. items.Select(item => ToTick(item, receivedAt)).OfType<PriceTick>()];
    }

    private static PriceTick? ToTick(JsonElement item, DateTimeOffset receivedAt)
    {
        if (item.ValueKind != JsonValueKind.Object) return null;
        var market = Text(item, "market");
        if (market is null || !market.EndsWith(EuroMarketSuffix, StringComparison.Ordinal)) return null;
        if (BitvavoClient.ParseNullableDecimal(Text(item, "last")) is not { } last || last <= 0) return null;
        var at = item.TryGetProperty("timestamp", out var timestamp) ? BitvavoClient.ReadTime(timestamp) : null;
        return new PriceTick(
            market[..^EuroMarketSuffix.Length],
            last,
            BitvavoPriceSource.PercentChange(BitvavoClient.ParseNullableDecimal(Text(item, "open")), last),
            at ?? receivedAt);
    }

    private static string? Text(JsonElement item, string property) =>
        item.TryGetProperty(property, out var value) ? BitvavoClient.ReadText(value) : null;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Live prices disconnected; retrying in {Seconds}s: {Reason}")]
    private static partial void LogDisconnected(ILogger logger, double seconds, string reason);
}
