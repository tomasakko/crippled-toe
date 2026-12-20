using System.Text.Json;
using System.Text.Json.Serialization;
using CrippledToe.News;
using CrippledToe.Portfolio.Exchanges;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace CrippledToe.Api.Tests;

/// <summary>Test hosts: simulated prices at a fixed €80,000 and a fresh data folder.</summary>
internal static class TestApps
{
    /// <summary>The API's JSON shape: camelCase with enums as camelCase strings.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static WebApplicationFactory<Program> Simulated(ApiFactory factory) => factory.WithWebHostBuilder(b => b
        .UseSetting("LivePrices:Source", "Simulated")
        .UseSetting("LivePrices:SimulatedInterval", "00:00:00.050")
        .UseSetting("Storage:DataDirectory", Directory.CreateTempSubdirectory("crippled-toe-api-tests-").FullName)
        .ConfigureTestServices(s => s.AddSingleton<IPriceSource, FixedPrices>()));

    public static HubConnection ConnectHub(WebApplicationFactory<Program> app) => new HubConnectionBuilder()
        .WithUrl(new Uri(app.Server.BaseAddress, PriceHub.Path), o =>
        {
            o.HttpMessageHandlerFactory = _ => app.Server.CreateHandler();
            o.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
            o.AccessTokenProvider = () => Task.FromResult<string?>(ApiFactory.SessionToken(app));
        })
        .AddJsonProtocol(o => o.PayloadSerializerOptions = Json)
        .Build();

    /// <summary>One fixed Bitcoin article, tagged to every coin asked for, so no feed is read.</summary>
    internal sealed class OneArticleReader : INewsReader
    {
        public Task<NewsReadResult> ReadAsync(IReadOnlyList<Coin> coins, CancellationToken ct = default)
        {
            var now = DateTimeOffset.UtcNow;
            NewsArticle article = new()
            {
                Title = "Bitcoin rallies past a record",
                Url = new Uri("https://example.com/btc"),
                Source = "Decrypt",
                PublishedAt = now.AddHours(-2),
                Coins = ["BTC"],
                FoundVia = ["rss:Decrypt"],
            };
            return Task.FromResult(new NewsReadResult(now, coins.ToDictionary(c => c.Symbol, _ => (IReadOnlyList<NewsArticle>)[article]), []));
        }
    }

    private sealed class FixedPrices : IPriceSource
    {
        public Task<IReadOnlyDictionary<string, CoinQuote>> GetQuotesAsync(IReadOnlyCollection<string> symbols, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<string, CoinQuote>>(
                symbols.ToDictionary(s => s, s => new CoinQuote(s, s, 80_000m, 2m, null, null)));
    }
}
