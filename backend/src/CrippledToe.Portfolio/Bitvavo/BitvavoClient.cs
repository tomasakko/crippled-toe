using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Options;

namespace CrippledToe.Portfolio.Bitvavo;

/// <summary>Thin REST client for the Bitvavo calls the portfolio needs. Named HttpClient: <see cref="ClientName"/>.</summary>
internal sealed class BitvavoClient(IHttpClientFactory httpClientFactory, IOptions<BitvavoOptions> options, TimeProvider clock)
{
    public const string ClientName = "CrippledToe.Bitvavo";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    // Account (View permission).
    public Task<List<BalanceDto>> GetBalanceAsync(ExchangeCredentials credentials, CancellationToken ct) =>
        SendAsync<List<BalanceDto>>("balance", credentials, ct);

    public Task<List<StakingBalanceDto>> GetStakingBalanceAsync(ExchangeCredentials credentials, CancellationToken ct) =>
        SendAsync<List<StakingBalanceDto>>("stakingBalance", credentials, ct);

    public const int HistoryPageSize = 100;

    /// <summary>One page of the account's buys since <paramref name="since"/>, newest first.</summary>
    public Task<AccountHistoryDto> GetBuyHistoryAsync(ExchangeCredentials credentials, DateTimeOffset since, int page, CancellationToken ct) =>
        SendAsync<AccountHistoryDto>(
            string.Create(CultureInfo.InvariantCulture, $"account/history?type=buy&fromDate={since.ToUnixTimeMilliseconds()}&maxItems={HistoryPageSize}&page={page}"),
            credentials,
            ct);

    // Public market data.
    public Task<List<Ticker24hDto>> GetTickers24hAsync(CancellationToken ct) => SendAsync<List<Ticker24hDto>>("ticker/24h", null, ct);

    public Task<List<AssetDto>> GetAssetsAsync(CancellationToken ct) => SendAsync<List<AssetDto>>("assets", null, ct);

    /// <summary>Candles of <paramref name="interval"/> (e.g. <c>15m</c>, <c>1d</c>), newest first: [timestamp, open, high, low, close, volume].</summary>
    public async Task<IReadOnlyList<Candle>> GetCandlesAsync(string market, string interval, int limit, CancellationToken ct)
    {
        var rows = await SendAsync<List<List<JsonElement>>>(
            string.Create(CultureInfo.InvariantCulture, $"{Uri.EscapeDataString(market)}/candles?interval={Uri.EscapeDataString(interval)}&limit={limit}"), null, ct)
            .ConfigureAwait(false);
        var candles = new List<Candle>(rows.Count);
        foreach (var row in rows)
        {
            if (row.Count < 5 || !TryReadInt64(row[0], out var startMs)) continue;
            candles.Add(new Candle(DateTimeOffset.FromUnixTimeMilliseconds(startMs), ParseDecimal(ReadText(row[4]))));
        }
        return candles;
    }

    /// <summary>Signed with <paramref name="credentials"/> when given; public otherwise.</summary>
    private async Task<T> SendAsync<T>(string pathAndQuery, ExchangeCredentials? credentials, CancellationToken ct)
    {
        var o = options.Value;
        var client = httpClientFactory.CreateClient(ClientName);
        var uri = new Uri(o.BaseUrl, pathAndQuery);
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        if (credentials is not null)
        {
            var timestamp = clock.GetUtcNow().ToUnixTimeMilliseconds();
            request.Headers.Add("Bitvavo-Access-Key", credentials.ApiKey);
            request.Headers.Add("Bitvavo-Access-Timestamp", timestamp.ToString(CultureInfo.InvariantCulture));
            request.Headers.Add("Bitvavo-Access-Window", o.AccessWindowMs.ToString(CultureInfo.InvariantCulture));
            request.Headers.Add("Bitvavo-Access-Signature", BitvavoSigner.Sign(credentials.ApiSecret, timestamp, "GET", uri.PathAndQuery));
        }

        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            throw new ExchangeException(ExchangeErrorKind.Unavailable, "Couldn't reach Bitvavo. Check your internet connection and try again.", ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw await ToExceptionAsync(response, ct).ConfigureAwait(false);
            }
            try
            {
                return await response.Content.ReadFromJsonAsync<T>(Json, ct).ConfigureAwait(false)
                    ?? throw new ExchangeException(ExchangeErrorKind.BadResponse, "Bitvavo sent an empty answer.");
            }
            catch (JsonException ex)
            {
                throw new ExchangeException(ExchangeErrorKind.BadResponse, "Bitvavo sent an answer we couldn't read.", ex);
            }
        }
    }

    private static async Task<ExchangeException> ToExceptionAsync(HttpResponseMessage response, CancellationToken ct)
    {
        ErrorDto? error = null;
        try
        {
            error = await response.Content.ReadFromJsonAsync<ErrorDto>(Json, ct).ConfigureAwait(false);
        }
        catch (JsonException)
        {
            // Not Bitvavo's error shape (e.g. a Cloudflare page): fall back to the status code.
        }

        var status = (int)response.StatusCode;
        var detail = error?.Error is { Length: > 0 } text ? $" Bitvavo says: \"{text}\" (code {error.ErrorCode})." : "";
        // Bitvavo error codes: 3xx = authentication / permissions, 105 and 110 = rate limit.
        if (response.StatusCode is HttpStatusCode.TooManyRequests || error?.ErrorCode is 105 or 110)
        {
            return new ExchangeException(ExchangeErrorKind.RateLimited, "Bitvavo is limiting requests right now. Try again in a minute." + detail);
        }
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden || error?.ErrorCode is >= 300 and < 400)
        {
            return new ExchangeException(
                ExchangeErrorKind.Unauthorized,
                "Bitvavo refused the API key. Check the key and secret, that the key has View access, and the IP whitelist." + detail);
        }
        return new ExchangeException(ExchangeErrorKind.Unavailable, $"Bitvavo answered with an error (HTTP {status})." + detail);
    }

    // Bitvavo sends numbers as strings, but don't fail a whole refresh if one arrives as a JSON number.
    internal static string? ReadText(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number => value.GetRawText(),
        _ => null,
    };

    /// <summary>Bitvavo documents ISO 8601 text; accept Unix milliseconds too.</summary>
    internal static DateTimeOffset? ReadTime(JsonElement value) =>
        TryReadInt64(value, out var ms) ? DateTimeOffset.FromUnixTimeMilliseconds(ms)
        : DateTimeOffset.TryParse(ReadText(value), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at
        : null;

    private static bool TryReadInt64(JsonElement value, out long result)
    {
        result = 0;
        return value.ValueKind == JsonValueKind.Number ? value.TryGetInt64(out result)
            : long.TryParse(ReadText(value), NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
    }

    internal static decimal ParseDecimal(string? value) =>
        decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : 0m;

    internal static decimal? ParseNullableDecimal(string? value) =>
        decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null;
}

internal sealed record BalanceDto(string Symbol, string? Available, string? InOrder);

internal sealed record StakingBalanceDto(string Symbol, string? Amount);

internal sealed record Ticker24hDto(string Market, string? Open, string? Last);

internal sealed record AssetDto(string Symbol, string? Name);

internal sealed record AccountHistoryDto(List<TransactionDto>? Items, int CurrentPage, int TotalPages);

/// <summary>A buy sends euros (<c>sentCurrency</c> EUR) and receives the coin; fees are separate.</summary>
internal sealed record TransactionDto(
    string? Type,
    JsonElement ExecutedAt,
    string? SentCurrency,
    JsonElement SentAmount,
    string? ReceivedCurrency,
    string? FeesCurrency,
    JsonElement FeesAmount);

internal sealed record ErrorDto(int ErrorCode, string? Error);

internal sealed record Candle(DateTimeOffset Start, decimal Close);
