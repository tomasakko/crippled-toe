using System.Text.Json;
using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CrippledToe.Portfolio.Live;

/// <summary>Bitvavo's <c>ticker24h</c> channel: last price and 24h open, about once a second per market.</summary>
internal sealed class BitvavoTickerFeed(IOptions<LivePriceOptions> options, TimeProvider clock, ILogger<BitvavoTickerFeed> logger)
    : WebSocketTickerFeed(options, clock, logger)
{
    private const string Channel = "ticker24h";
    private const string EuroMarketSuffix = "-EUR";

    protected override Uri Url { get; } = options.Value.BitvavoWebSocketUrl;

    protected override object Subscription(string symbol, bool isOn) => new
    {
        action = isOn ? "subscribe" : "unsubscribe",
        channels = new[] { new { name = Channel, markets = new[] { $"{symbol}{EuroMarketSuffix}" } } },
    };

    protected override IReadOnlyList<PriceTick> ReadTicks(ReadOnlyMemory<byte> json, DateTimeOffset receivedAt) => ParseTicks(json, receivedAt);

    /// <summary>Prices in a <c>ticker24h</c> event; empty for other events (subscribed, errors).</summary>
    /// <param name="receivedAt">Used when an item has no timestamp.</param>
    internal static IReadOnlyList<PriceTick> ParseTicks(ReadOnlyMemory<byte> json, DateTimeOffset receivedAt)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || JsonText.ReadText(root, "event") != Channel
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
        var market = JsonText.ReadText(item, "market");
        if (market is null || !market.EndsWith(EuroMarketSuffix, StringComparison.Ordinal)) return null;
        if (JsonText.ParseNullableDecimal(JsonText.ReadText(item, "last")) is not { } last || last <= 0) return null;
        var at = item.TryGetProperty("timestamp", out var timestamp) ? JsonText.ReadTime(timestamp) : null;
        return new PriceTick(
            market[..^EuroMarketSuffix.Length],
            last,
            Candles.PercentChange(JsonText.ParseNullableDecimal(JsonText.ReadText(item, "open")), last),
            at ?? receivedAt);
    }
}
