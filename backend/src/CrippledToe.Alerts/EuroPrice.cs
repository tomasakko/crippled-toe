using System.Globalization;

namespace CrippledToe.Alerts;

/// <summary>A coin price as text. Coins can cost far less than a cent, so small prices keep their decimals.</summary>
internal static class EuroPrice
{
    public static string Format(decimal price) => "€" + price.ToString(price < 1 ? "0.##########" : "#,0.##", CultureInfo.InvariantCulture);
}
