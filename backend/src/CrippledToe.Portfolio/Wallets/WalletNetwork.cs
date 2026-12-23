using System.Net;
using System.Net.Http.Json;
using CrippledToe.Portfolio.Exchanges;

namespace CrippledToe.Portfolio.Wallets;

/// <summary>A blockchain whose public addresses can be read for free, without a key.</summary>
internal abstract class WalletNetwork(IHttpClientFactory httpClientFactory)
{
    public const string ClientName = "wallets";

    /// <summary>Ticker of the network's own coin, e.g. <c>BTC</c>.</summary>
    public abstract string Symbol { get; }

    /// <summary>Name for the UI, e.g. <c>Bitcoin</c>.</summary>
    public abstract string Name { get; }

    /// <summary>Public services that answer the same question; the next one is tried when one is down.</summary>
    protected abstract IReadOnlyList<Uri> Services { get; }

    /// <summary>True when <paramref name="address"/> has this network's form. The network itself checks for typing mistakes.</summary>
    public abstract bool Matches(string address);

    /// <summary>Coins on <paramref name="address"/>. Throws <see cref="ExchangeException"/> when no service can tell.</summary>
    public async Task<decimal> GetBalanceAsync(string address, CancellationToken ct)
    {
        ExchangeException? failure = null;
        foreach (var service in Services)
        {
            try
            {
                return await ReadBalanceAsync(service, address, ct).ConfigureAwait(false);
            }
            catch (ExchangeException ex) when (ex.Kind != ExchangeErrorKind.InvalidAddress)
            {
                failure = ex;
            }
        }
        throw failure ?? new ExchangeException($"There is no service to read {Name} addresses.");
    }

    protected abstract Task<decimal> ReadBalanceAsync(Uri service, string address, CancellationToken ct);

    protected Task<T> GetAsync<T>(Uri uri, CancellationToken ct) => SendAsync<T>(new HttpRequestMessage(HttpMethod.Get, uri), ct);

    protected Task<T> PostAsync<T>(Uri uri, object body, CancellationToken ct) =>
        SendAsync<T>(new HttpRequestMessage(HttpMethod.Post, uri) { Content = JsonContent.Create(body) }, ct);

    private async Task<T> SendAsync<T>(HttpRequestMessage request, CancellationToken ct)
    {
        using var ownedRequest = request;
        using var client = httpClientFactory.CreateClient(ClientName);
        var service = request.RequestUri!.Host;
        using var response = await ExchangeHttp.SendAsync(client, request, service, ct).ConfigureAwait(false);
        if (response.IsSuccessStatusCode) return await ExchangeHttp.ReadAsync<T>(response, service, ct).ConfigureAwait(false);
        throw response.StatusCode switch
        {
            HttpStatusCode.BadRequest => new ExchangeException(
                ExchangeErrorKind.InvalidAddress, $"This {Name} address doesn't exist. Check for a typing mistake, or copy it again."),
            HttpStatusCode.TooManyRequests => new ExchangeException(
                ExchangeErrorKind.RateLimited, $"{service} got too many requests. Try again in a minute."),
            _ => new ExchangeException(
                ExchangeErrorKind.Unavailable, $"{service} can't answer right now (HTTP {(int)response.StatusCode}). Try again later."),
        };
    }
}
