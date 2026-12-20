using System.Text.Json;
using System.Text.Json.Serialization;
using CrippledToe.Portfolio.Exchanges;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace CrippledToe.Api.Tests;

/// <summary>Test hosts: simulated prices at a fixed €80,000 and a fresh data folder.</summary>
internal static class TestApps
{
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
        .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)))
        .Build();

    private sealed class FixedPrices : IPriceSource
    {
        public Task<IReadOnlyDictionary<string, CoinQuote>> GetQuotesAsync(IReadOnlyCollection<string> symbols, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<string, CoinQuote>>(
                symbols.ToDictionary(s => s, s => new CoinQuote(s, s, 80_000m, 2m, null, null)));
    }
}
