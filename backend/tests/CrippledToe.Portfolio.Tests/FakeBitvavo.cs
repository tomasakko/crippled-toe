using System.Net;
using System.Text;
using CrippledToe.Portfolio.Bitvavo;
using CrippledToe.Portfolio.Kraken;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace CrippledToe.Portfolio.Tests;

/// <summary>Answers Bitvavo paths with canned JSON and records every request.</summary>
internal sealed class FakeBitvavoHandler : HttpMessageHandler
{
    private readonly Dictionary<string, (HttpStatusCode Status, string Body)> _routes = new(StringComparer.Ordinal);

    public List<HttpRequestMessage> Requests { get; } = [];

    /// <summary>Path after <c>/v2/</c>, without the query, e.g. <c>balance</c> or <c>BTC-EUR/candles</c>.</summary>
    public FakeBitvavoHandler On(string path, string body, HttpStatusCode status = HttpStatusCode.OK)
    {
        _routes[path] = (status, body);
        return this;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        var path = request.RequestUri!.AbsolutePath["/v2/".Length..];
        var (status, body) = _routes.TryGetValue(path, out var route)
            ? route
            : (HttpStatusCode.NotFound, """{"errorCode":205,"error":"market parameter is invalid."}""");
        return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
    }
}

internal static class FakeBitvavo
{
    public static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    /// <param name="dataDirectory">Where entered keys are stored; a fresh temp folder when null.</param>
    public static ServiceProvider Services(
        FakeBitvavoHandler handler, bool withKey = true, FakeTimeProvider? clock = null, string? dataDirectory = null, FakeKrakenHandler? kraken = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.Configure<CrippledToe.Portfolio.Exchanges.CredentialStoreOptions>(o => o.DataDirectory = dataDirectory ?? TempDirectory());
        services.AddSingleton<TimeProvider>(clock ?? new FakeTimeProvider(Now));
        services.AddPortfolio(configureBitvavo: o =>
        {
            if (!withKey) return;
            o.ApiKey = "test-key";
            o.ApiSecret = "test-secret";
        });
        services.AddHttpClient(BitvavoClient.ClientName).ConfigurePrimaryHttpMessageHandler(() => handler);
        services.AddHttpClient(KrakenClient.ClientName).ConfigurePrimaryHttpMessageHandler(() => kraken ?? new FakeKrakenHandler());
        return services.BuildServiceProvider();
    }

    public static string TempDirectory() =>
        Directory.CreateTempSubdirectory("crippled-toe-tests-").FullName;

    public static string Candles(params (DateTimeOffset Start, decimal Close)[] candles) =>
        "[" + string.Join(",", candles.Select(c =>
            $"[{c.Start.ToUnixTimeMilliseconds()},\"1\",\"1\",\"1\",\"{c.Close.ToString(System.Globalization.CultureInfo.InvariantCulture)}\",\"1\"]")) + "]";

    public static IOptions<BitvavoOptions> Options(this ServiceProvider sp) => sp.GetRequiredService<IOptions<BitvavoOptions>>();
}
