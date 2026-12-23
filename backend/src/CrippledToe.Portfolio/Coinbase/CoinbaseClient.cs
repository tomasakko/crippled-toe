using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Options;

namespace CrippledToe.Portfolio.Coinbase;

/// <summary>Thin REST client for the Coinbase calls the portfolio needs. Named HttpClient: <see cref="ClientName"/>.</summary>
internal sealed class CoinbaseClient(IHttpClientFactory httpClientFactory, IOptions<CoinbaseOptions> options, TimeProvider clock)
{
    public const string ClientName = "CrippledToe.Coinbase";

    /// <summary>The most Coinbase gives per page.</summary>
    private const int PageSize = 100;

    private const string Exchange = "Coinbase";

    /// <summary>What the key may do, and the portfolio it belongs to.</summary>
    public Task<KeyPermissionsDto> GetPermissionsAsync(ExchangeCredentials credentials, CancellationToken ct) =>
        GetAsync<KeyPermissionsDto>("api/v3/brokerage/key_permissions", "", credentials, ct);

    /// <summary>Everything held in a portfolio, staked coins included.</summary>
    public async Task<IReadOnlyList<PositionDto>> GetPositionsAsync(string portfolioId, ExchangeCredentials credentials, CancellationToken ct)
    {
        var answer = await GetAsync<BreakdownAnswerDto>($"api/v3/brokerage/portfolios/{Uri.EscapeDataString(portfolioId)}", "", credentials, ct).ConfigureAwait(false);
        return answer.Breakdown?.Positions
            ?? throw new ExchangeException(ExchangeErrorKind.BadResponse, "Coinbase sent an answer without balances.");
    }

    public Task<PageDto<AccountDto>> GetAccountsAsync(string? after, ExchangeCredentials credentials, CancellationToken ct) =>
        GetAsync<PageDto<AccountDto>>("v2/accounts", PageQuery(after), credentials, ct);

    /// <summary>What happened on one account, newest first.</summary>
    public Task<PageDto<TransactionDto>> GetTransactionsAsync(string accountId, string? after, ExchangeCredentials credentials, CancellationToken ct) =>
        GetAsync<PageDto<TransactionDto>>($"v2/accounts/{Uri.EscapeDataString(accountId)}/transactions", PageQuery(after), credentials, ct);

    private static string PageQuery(string? after) =>
        $"?limit={PageSize}" + (after is null ? "" : $"&starting_after={Uri.EscapeDataString(after)}");

    private async Task<T> GetAsync<T>(string path, string query, ExchangeCredentials credentials, CancellationToken ct)
    {
        var uri = new Uri(options.Value.BaseUrl, path + query);
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken(credentials, $"GET {uri.Host}{uri.AbsolutePath}"));

        using var client = httpClientFactory.CreateClient(ClientName);
        using var response = await ExchangeHttp.SendAsync(client, request, Exchange, ct).ConfigureAwait(false);
        if (response.IsSuccessStatusCode) return await ExchangeHttp.ReadAsync<T>(response, Exchange, ct).ConfigureAwait(false);
        throw response.StatusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new ExchangeException(
                ExchangeErrorKind.Unauthorized,
                "Coinbase refused the API key. Check the key name and private key, that the key has View permission, and its IP allowlist."),
            HttpStatusCode.TooManyRequests => new ExchangeException(
                ExchangeErrorKind.RateLimited, "Coinbase is limiting requests right now. Try again in a minute."),
            _ => new ExchangeException(
                ExchangeErrorKind.Unavailable, $"Coinbase answered with an error (HTTP {(int)response.StatusCode}). Try again in a minute."),
        };
    }

    private string CreateToken(ExchangeCredentials credentials, string call)
    {
        try
        {
            return CoinbaseSigner.CreateToken(credentials.ApiKey, credentials.ApiSecret, call, clock.GetUtcNow());
        }
        catch (FormatException ex)
        {
            throw new ExchangeException(
                ExchangeErrorKind.Unauthorized,
                "That isn't a Coinbase private key this app can use. Copy all of it, and choose ECDSA as the signature algorithm when you make the key.",
                ex);
        }
    }
}

internal sealed record KeyPermissionsDto(
    [property: JsonPropertyName("can_view")] bool CanView,
    [property: JsonPropertyName("can_trade")] bool CanTrade,
    [property: JsonPropertyName("can_transfer")] bool CanTransfer,
    [property: JsonPropertyName("portfolio_uuid")] string? PortfolioId);

internal sealed record BreakdownAnswerDto(BreakdownDto? Breakdown);

internal sealed record BreakdownDto([property: JsonPropertyName("spot_positions")] List<PositionDto>? Positions);

internal sealed record PositionDto(
    string? Asset,
    [property: JsonPropertyName("total_balance_crypto")] JsonElement Total,
    [property: JsonPropertyName("account_type")] string? AccountType);

internal sealed record PageDto<T>(List<T>? Data, PaginationDto? Pagination);

internal sealed record PaginationDto([property: JsonPropertyName("next_uri")] string? NextUri);

internal sealed record AccountDto(
    string? Id,
    MoneyDto? Balance,
    [property: JsonPropertyName("updated_at")] DateTimeOffset? UpdatedAt);

internal sealed record MoneyDto(JsonElement Amount, string? Currency);

/// <param name="Worth">The amount in the user's own currency.</param>
internal sealed record TransactionDto(
    string? Id,
    string? Type,
    string? Status,
    MoneyDto? Amount,
    [property: JsonPropertyName("native_amount")] MoneyDto? Worth,
    [property: JsonPropertyName("created_at")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("advanced_trade_fill")] FillDto? Fill);

internal sealed record FillDto(
    [property: JsonPropertyName("product_id")] string? ProductId,
    [property: JsonPropertyName("order_side")] string? Side,
    JsonElement Commission);
