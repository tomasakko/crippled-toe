using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CrippledToe.Portfolio.Exchanges;

/// <summary>Sends requests to an exchange and turns failures into an <see cref="ExchangeException"/> the user can read.</summary>
internal static class ExchangeHttp
{
    public const string UserAgent = "CrippledToe/0.1";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    public static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpRequestMessage request, string exchange, CancellationToken ct)
    {
        try
        {
            return await client.SendAsync(request, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            throw new ExchangeException(ExchangeErrorKind.Unavailable, $"Couldn't reach {exchange}. Check your internet connection and try again.", ex);
        }
    }

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response, string exchange, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(Json, ct).ConfigureAwait(false)
                ?? throw new ExchangeException(ExchangeErrorKind.BadResponse, $"{exchange} sent an empty answer.");
        }
        catch (JsonException ex)
        {
            throw new ExchangeException(ExchangeErrorKind.BadResponse, $"{exchange} sent an answer we couldn't read.", ex);
        }
    }
}
