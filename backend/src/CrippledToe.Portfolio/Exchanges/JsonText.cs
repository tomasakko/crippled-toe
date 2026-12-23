using System.Globalization;
using System.Text.Json;

namespace CrippledToe.Portfolio.Exchanges;

/// <summary>Exchanges send numbers as text, but don't fail a whole refresh if one arrives as a JSON number.</summary>
internal static class JsonText
{
    public static string? ReadText(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number => value.GetRawText(),
        _ => null,
    };

    /// <summary>The text of <paramref name="property"/>, or null when it isn't there.</summary>
    public static string? ReadText(JsonElement item, string property) =>
        item.TryGetProperty(property, out var value) ? ReadText(value) : null;

    /// <summary>ISO 8601 text or Unix milliseconds.</summary>
    public static DateTimeOffset? ReadTime(JsonElement value) =>
        TryReadInt64(value, out var ms) ? DateTimeOffset.FromUnixTimeMilliseconds(ms)
        : DateTimeOffset.TryParse(ReadText(value), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at
        : null;

    public static bool TryReadInt64(JsonElement value, out long result)
    {
        result = 0;
        return value.ValueKind == JsonValueKind.Number ? value.TryGetInt64(out result)
            : long.TryParse(ReadText(value), NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
    }

    public static decimal ParseDecimal(string? value) => ParseNullableDecimal(value) ?? 0m;

    public static decimal? ParseNullableDecimal(string? value) =>
        decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null;
}
