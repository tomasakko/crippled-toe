namespace CrippledToe.Portfolio.Exchanges;

/// <summary>An exchange API key and secret. <see cref="ToString"/> never prints them.</summary>
public sealed record ExchangeCredentials(string ApiKey, string ApiSecret)
{
    public const int MaxLength = 512;

    /// <summary>
    /// Null when both look like a real key: printable, at most <see cref="MaxLength"/> characters. Only the secret
    /// may hold spaces and line breaks, because Coinbase's private key does.
    /// </summary>
    public static string? Problem(string? apiKey, string? apiSecret)
    {
        if (!IsWellFormed(apiKey) || apiKey!.Any(char.IsWhiteSpace)) return "Enter the API key exactly as the exchange showed it.";
        if (!IsWellFormed(apiSecret)) return "Enter the API secret exactly as the exchange showed it.";
        return null;
    }

    private static bool IsWellFormed(string? value) =>
        value is { Length: > 0 and <= MaxLength } && value.All(c => c is (>= ' ' and <= '~') or '\r' or '\n');

    public override string ToString() => "ExchangeCredentials { *** }";
}
