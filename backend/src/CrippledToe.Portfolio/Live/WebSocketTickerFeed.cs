using System.Buffers;
using System.Net.WebSockets;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CrippledToe.Portfolio.Live;

/// <summary>
/// An exchange's public WebSocket (no key). Connects only while someone watches, follows the watch list
/// with subscribe/unsubscribe messages, and reconnects with a growing delay when the line drops.
/// </summary>
internal abstract partial class WebSocketTickerFeed(IOptions<LivePriceOptions> options, TimeProvider clock, ILogger logger) : ITickerFeed
{
    private const int MaxMessageBytes = 1 << 20;
    private static readonly TimeSpan FirstReconnectDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan KeepAlive = TimeSpan.FromSeconds(15);

    protected abstract Uri Url { get; }

    /// <summary>The message that starts or stops prices for one coin.</summary>
    protected abstract object Subscription(string symbol, bool isOn);

    /// <summary>Prices in a message; empty for other messages (subscribed, errors).</summary>
    /// <param name="receivedAt">Used when an item has no timestamp.</param>
    protected abstract IReadOnlyList<PriceTick> ReadTicks(ReadOnlyMemory<byte> json, DateTimeOffset receivedAt);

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
                LogDisconnected(logger, Url.Host, delay.TotalSeconds, ex.Message);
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
        await socket.ConnectAsync(Url, ct).ConfigureAwait(false);
        using var connection = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var receivedAny = false;
        var receiving = ReceiveAsync(socket, async tick =>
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

    private async Task SyncSubscriptionsAsync(ClientWebSocket socket, HashSet<string> subscribed, IReadOnlySet<string> wanted, CancellationToken ct)
    {
        var add = wanted.Except(subscribed).ToList();
        var remove = subscribed.Except(wanted).ToList();
        // One message per market, so a coin the exchange doesn't list can't get the others refused with it.
        foreach (var symbol in add) await SendAsync(socket, Subscription(symbol, isOn: true), ct).ConfigureAwait(false);
        foreach (var symbol in remove) await SendAsync(socket, Subscription(symbol, isOn: false), ct).ConfigureAwait(false);
        subscribed.UnionWith(add);
        subscribed.ExceptWith(remove);
    }

    private static Task SendAsync(ClientWebSocket socket, object message, CancellationToken ct) =>
        socket.SendAsync(JsonSerializer.SerializeToUtf8Bytes(message), WebSocketMessageType.Text, endOfMessage: true, ct);

    private async Task ReceiveAsync(
        ClientWebSocket socket, Func<PriceTick, ValueTask> onTick, CancellationToken ct)
    {
        var buffer = new ArrayBufferWriter<byte>();
        while (socket.State == WebSocketState.Open)
        {
            buffer.Clear();
            ValueWebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync(buffer.GetMemory(4096), ct).AsTask().WaitAsync(options.Value.IdleTimeout, ct).ConfigureAwait(false);
                buffer.Advance(result.Count);
                if (buffer.WrittenCount > MaxMessageBytes) throw new WebSocketException(WebSocketError.Faulted, "Message too large.");
            }
            while (!result.EndOfMessage);

            if (result.MessageType == WebSocketMessageType.Close) return;
            foreach (var tick in ReadTicks(buffer.WrittenMemory, clock.GetUtcNow())) await onTick(tick).ConfigureAwait(false);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Live prices from {Host} disconnected; retrying in {Seconds}s: {Reason}")]
    private static partial void LogDisconnected(ILogger logger, string host, double seconds, string reason);
}
