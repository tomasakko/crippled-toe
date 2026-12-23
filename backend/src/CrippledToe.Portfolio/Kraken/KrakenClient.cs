using System.Globalization;
using System.Text;
using System.Text.Json;
using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Options;

namespace CrippledToe.Portfolio.Kraken;

/// <summary>Thin REST client for the Kraken calls the portfolio needs. Named HttpClient: <see cref="ClientName"/>.</summary>
internal sealed class KrakenClient(IHttpClientFactory httpClientFactory, IOptions<KrakenOptions> options, TimeProvider clock) : IDisposable
{
    public const string ClientName = "CrippledToe.Kraken";

    private const string Exchange = "Kraken";
    private const string UnknownPair = "EQuery:Unknown asset pair";

    // Kraken refuses a nonce lower than the last one it saw, so signed calls go one at a time.
    private readonly SemaphoreSlim _signedCalls = new(1, 1);
    private long _lastNonce;

    public void Dispose() => _signedCalls.Dispose();

    /// <summary>What the key may do. Works for every valid key.</summary>
    public async Task<IReadOnlyList<string>> GetPermissionsAsync(ExchangeCredentials credentials, CancellationToken ct) =>
        (await SendSignedAsync<KeyInfoDto>("GetApiKeyInfo", [], credentials, ct).ConfigureAwait(false)).Permissions ?? [];

    /// <summary>Balances by Kraken's own asset names. Needs Query funds.</summary>
    public Task<Dictionary<string, KrakenBalanceDto>> GetBalancesAsync(ExchangeCredentials credentials, CancellationToken ct) =>
        SendSignedAsync<Dictionary<string, KrakenBalanceDto>>("BalanceEx", [], credentials, ct);

    /// <summary>One page of trades and instant buys and sells, newest first. Needs Query ledger entries.</summary>
    public Task<LedgerPageDto> GetTradeLedgerAsync(ExchangeCredentials credentials, DateTimeOffset from, DateTimeOffset? until, string? cursor, CancellationToken ct)
    {
        // Kraken leaves out the start itself, so ask from a second earlier.
        var start = from.ToUnixTimeSeconds() - 1;
        var form = new Dictionary<string, string>
        {
            ["type"] = "trade,sale",
            ["start"] = start.ToString(CultureInfo.InvariantCulture),
            ["with_cursor"] = "true",
        };
        if (until is { } end) form["end"] = end.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        if (cursor is not null) form["cursor"] = cursor;
        return SendSignedAsync<LedgerPageDto>("Ledgers", form, credentials, ct);
    }

    /// <summary>A coin's euro candles, newest first; empty when Kraken has no euro market for it.</summary>
    public async Task<IReadOnlyList<Candle>> GetCandlesAsync(string ticker, TimeSpan interval, DateTimeOffset since, CancellationToken ct)
    {
        var pair = KrakenAssets.EuroPairOf(ticker);
        var path = string.Create(
            CultureInfo.InvariantCulture,
            $"0/public/OHLC?pair={Uri.EscapeDataString(pair)}&interval={(int)interval.TotalMinutes}&since={since.ToUnixTimeSeconds()}&assetVersion=1");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(options.Value.BaseUrl, path));
        var answer = await SendAsync<Dictionary<string, JsonElement>>(request, ct).ConfigureAwait(false);
        if (answer.Error?.Contains(UnknownPair) == true) return [];
        if (!RequireResult(answer).TryGetValue(pair, out var rows) || rows.ValueKind != JsonValueKind.Array) return [];

        // Rows: [time, open, high, low, close, vwap, volume, count], oldest first.
        return [.. rows.EnumerateArray()
            .Where(row => row.ValueKind == JsonValueKind.Array && row.GetArrayLength() > 4)
            .Select(row => new Candle(ReadSeconds(row[0]), JsonText.ParseDecimal(JsonText.ReadText(row[4]))))
            .Reverse()];
    }

    internal static DateTimeOffset ReadSeconds(JsonElement value) =>
        DateTimeOffset.FromUnixTimeSeconds((long)JsonText.ParseDecimal(JsonText.ReadText(value)));

    private async Task<T> SendSignedAsync<T>(string method, Dictionary<string, string> form, ExchangeCredentials credentials, CancellationToken ct)
        where T : class
    {
        var uri = new Uri(options.Value.BaseUrl, $"0/private/{method}");
        await _signedCalls.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            _lastNonce = Math.Max(_lastNonce + 1, clock.GetUtcNow().ToUnixTimeMilliseconds());
            var body = string.Join('&', form
                .Prepend(new("nonce", _lastNonce.ToString(CultureInfo.InvariantCulture)))
                .Select(f => $"{f.Key}={Uri.EscapeDataString(f.Value)}"));
            using var request = new HttpRequestMessage(HttpMethod.Post, uri)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/x-www-form-urlencoded"),
            };
            request.Headers.Add("API-Key", credentials.ApiKey);
            request.Headers.Add("API-Sign", Sign(credentials.ApiSecret, uri.AbsolutePath, _lastNonce, body));
            return RequireResult(await SendAsync<T>(request, ct).ConfigureAwait(false));
        }
        finally
        {
            _signedCalls.Release();
        }
    }

    private static string Sign(string privateKey, string path, long nonce, string body)
    {
        try
        {
            return KrakenSigner.Sign(privateKey, path, nonce, body);
        }
        catch (FormatException ex)
        {
            throw new ExchangeException(ExchangeErrorKind.Unauthorized, "That isn't a complete Kraken private key. Copy it again, up to the last character.", ex);
        }
    }

    private async Task<AnswerDto<T>> SendAsync<T>(HttpRequestMessage request, CancellationToken ct)
        where T : class
    {
        var client = httpClientFactory.CreateClient(ClientName);
        using var response = await ExchangeHttp.SendAsync(client, request, Exchange, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw response.StatusCode == System.Net.HttpStatusCode.TooManyRequests
                ? RateLimited("")
                : new ExchangeException(ExchangeErrorKind.Unavailable, $"Kraken answered with an error (HTTP {(int)response.StatusCode}).");
        }
        return await ExchangeHttp.ReadAsync<AnswerDto<T>>(response, Exchange, ct).ConfigureAwait(false);
    }

    /// <summary>Kraken reports errors in the body of a successful answer.</summary>
    private static T RequireResult<T>(AnswerDto<T> answer)
        where T : class
    {
        if (answer.Error is { Count: > 0 } errors) throw ToException(errors[0]);
        return answer.Result ?? throw new ExchangeException(ExchangeErrorKind.BadResponse, "Kraken sent an empty answer.");
    }

    private static ExchangeException ToException(string error)
    {
        var detail = $" Kraken says: \"{error}\".";
        return error switch
        {
            _ when error.StartsWith("EAPI:Invalid key", StringComparison.Ordinal)
                || error.StartsWith("EAPI:Invalid signature", StringComparison.Ordinal)
                || error.StartsWith("EGeneral:Permission denied", StringComparison.Ordinal) =>
                new ExchangeException(
                    ExchangeErrorKind.Unauthorized,
                    "Kraken refused the API key. Check the key and private key, its permissions, and the IP restriction." + detail),
            _ when error.Contains("Rate limit", StringComparison.OrdinalIgnoreCase)
                || error.Contains("Throttled", StringComparison.OrdinalIgnoreCase)
                || error.Contains("Too many requests", StringComparison.OrdinalIgnoreCase) => RateLimited(detail),
            _ => new ExchangeException(ExchangeErrorKind.Unavailable, "Kraken answered with an error. Try again in a minute." + detail),
        };
    }

    private static ExchangeException RateLimited(string detail) =>
        new(ExchangeErrorKind.RateLimited, "Kraken is limiting requests right now. Try again in a minute." + detail);
}

internal sealed record AnswerDto<T>(List<string>? Error, T? Result)
    where T : class;

internal sealed record KeyInfoDto(List<string>? Permissions);

internal sealed record KrakenBalanceDto(
    JsonElement Balance,
    [property: System.Text.Json.Serialization.JsonPropertyName("hold_trade")] JsonElement HoldTrade);

internal sealed record LedgerPageDto(Dictionary<string, LedgerEntryDto>? Ledger, CursorDto? Cursor);

internal sealed record CursorDto(string? Next);

/// <summary>One side of a trade; both sides share a <paramref name="Refid"/>. What was paid has a negative amount.</summary>
internal sealed record LedgerEntryDto(string? Refid, JsonElement Time, string? Asset, JsonElement Amount, JsonElement Fee);
