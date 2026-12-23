using System.Globalization;
using System.Net;
using System.Text.Json;
using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Options;

namespace CrippledToe.Portfolio.Bitvavo;

/// <summary>Thin REST client for the Bitvavo calls the portfolio needs. Named HttpClient: <see cref="ClientName"/>.</summary>
internal sealed class BitvavoClient(IHttpClientFactory httpClientFactory, IOptions<BitvavoOptions> options, TimeProvider clock)
{
    public const string ClientName = "CrippledToe.Bitvavo";

    private const string Exchange = "Bitvavo";

    // Account (View permission).
    public Task<List<BalanceDto>> GetBalanceAsync(ExchangeCredentials credentials, CancellationToken ct) =>
        SendAsync<List<BalanceDto>>("balance", credentials, ct);

    public Task<List<StakingBalanceDto>> GetStakingBalanceAsync(ExchangeCredentials credentials, CancellationToken ct) =>
        SendAsync<List<StakingBalanceDto>>("stakingBalance", credentials, ct);

    public const int HistoryPageSize = 100;

    /// <summary>One page of the account's transactions of one type: <c>buy</c> or <c>sell</c>.</summary>
    public Task<AccountHistoryDto> GetHistoryAsync(
        ExchangeCredentials credentials, string type, DateTimeOffset from, DateTimeOffset? until, int page, CancellationToken ct)
    {
        var query = string.Create(
            CultureInfo.InvariantCulture, $"type={type}&fromDate={from.ToUnixTimeMilliseconds()}&maxItems={HistoryPageSize}&page={page}");
        if (until is { } end) query += string.Create(CultureInfo.InvariantCulture, $"&toDate={end.ToUnixTimeMilliseconds()}");
        return SendAsync<AccountHistoryDto>($"account/history?{query}", credentials, ct);
    }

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
            if (row.Count < 5 || !JsonText.TryReadInt64(row[0], out var startMs)) continue;
            candles.Add(new Candle(DateTimeOffset.FromUnixTimeMilliseconds(startMs), JsonText.ParseDecimal(JsonText.ReadText(row[4]))));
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

        using var response = await ExchangeHttp.SendAsync(client, request, Exchange, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw await ToExceptionAsync(response, ct).ConfigureAwait(false);
        }
        return await ExchangeHttp.ReadAsync<T>(response, Exchange, ct).ConfigureAwait(false);
    }

    private static async Task<ExchangeException> ToExceptionAsync(HttpResponseMessage response, CancellationToken ct)
    {
        ErrorDto? error = null;
        try
        {
            error = await ExchangeHttp.ReadAsync<ErrorDto>(response, Exchange, ct).ConfigureAwait(false);
        }
        catch (ExchangeException)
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
}

internal sealed record BalanceDto(string Symbol, string? Available, string? InOrder);

internal sealed record StakingBalanceDto(string Symbol, string? Amount);

internal sealed record Ticker24hDto(string Market, string? Open, string? Last);

internal sealed record AssetDto(string Symbol, string? Name);

internal sealed record AccountHistoryDto(List<TransactionDto>? Items, int CurrentPage, int TotalPages);

/// <summary>A buy sends euros and receives the coin, a sale the other way around; fees are separate.</summary>
internal sealed record TransactionDto(
    string? Type,
    JsonElement ExecutedAt,
    string? SentCurrency,
    JsonElement SentAmount,
    string? ReceivedCurrency,
    JsonElement ReceivedAmount,
    string? FeesCurrency,
    JsonElement FeesAmount);

internal sealed record ErrorDto(int ErrorCode, string? Error);
