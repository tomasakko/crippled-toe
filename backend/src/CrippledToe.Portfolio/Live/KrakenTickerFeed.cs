using System.Text.Json;
using CrippledToe.Portfolio.Exchanges;
using CrippledToe.Portfolio.Kraken;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CrippledToe.Portfolio.Live;

/// <summary>Kraken's <c>ticker</c> channel: last price and 24h change, on every trade.</summary>
internal sealed class KrakenTickerFeed(IOptions<LivePriceOptions> options, TimeProvider clock, ILogger<KrakenTickerFeed> logger)
    : WebSocketTickerFeed(options, clock, logger)
{
    private const string Channel = "ticker";

    protected override Uri Url { get; } = options.Value.KrakenWebSocketUrl;

    protected override object Subscription(string symbol, bool isOn) => new
    {
        method = isOn ? "subscribe" : "unsubscribe",
        @params = new { channel = Channel, symbol = new[] { KrakenAssets.EuroPairOf(symbol) } },
    };

    protected override IReadOnlyList<PriceTick> ReadTicks(ReadOnlyMemory<byte> json, DateTimeOffset receivedAt) => ParseTicks(json, receivedAt);

    internal static IReadOnlyList<PriceTick> ParseTicks(ReadOnlyMemory<byte> json, DateTimeOffset receivedAt)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || JsonText.ReadText(root, "channel") != Channel
            || !root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
        {
            return [];
        }
        return [.. data.EnumerateArray().Select(item => ToTick(item, receivedAt)).OfType<PriceTick>()];
    }

    private static PriceTick? ToTick(JsonElement item, DateTimeOffset receivedAt)
    {
        if (item.ValueKind != JsonValueKind.Object || KrakenAssets.CoinOfEuroPair(JsonText.ReadText(item, "symbol")) is not { } symbol) return null;
        if (JsonText.ParseNullableDecimal(JsonText.ReadText(item, "last")) is not { } last || last <= 0) return null;
        var at = item.TryGetProperty("timestamp", out var timestamp) ? JsonText.ReadTime(timestamp) : null;
        return new PriceTick(symbol, last, JsonText.ParseNullableDecimal(JsonText.ReadText(item, "change_pct")), at ?? receivedAt);
    }
}
