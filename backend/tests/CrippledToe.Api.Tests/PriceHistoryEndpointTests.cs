using System.Net;
using System.Text.Json;
using CrippledToe.Portfolio;
using CrippledToe.Portfolio.Exchanges;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace CrippledToe.Api.Tests;

public sealed class PriceHistoryEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private WebApplicationFactory<Program> App() => TestApps.Simulated(factory).WithWebHostBuilder(b => b
        .ConfigureTestServices(s => s.AddSingleton<IPriceHistory, TwoPointHistory>()));

    [Fact]
    public async Task Charts_come_per_coin_and_coins_without_one_are_left_out()
    {
        await using var app = App();
        using var client = app.CreateClient();

        using var doc = JsonDocument.Parse(await client.GetStringAsync(new Uri("/api/prices/history?symbols=btc,eth,none,btc&range=1w", UriKind.Relative)));

        var root = doc.RootElement;
        Assert.Equal("1W", root.GetProperty("range").GetString());
        var coins = root.GetProperty("coins");
        Assert.Equal(["BTC", "ETH"], coins.EnumerateObject().Select(c => c.Name));
        var first = coins.GetProperty("BTC")[0];
        Assert.Equal(100m, first.GetProperty("priceEur").GetDecimal());
        Assert.True(first.TryGetProperty("time", out _));
    }

    [Theory]
    [InlineData("/api/prices/history?symbols=BTC&range=5Y")]
    [InlineData("/api/prices/history?symbols=%3Cscript%3E&range=1D")]
    [InlineData("/api/prices/history?range=1D")]
    public async Task Bad_questions_are_bad_requests(string url)
    {
        await using var app = App();
        using var client = app.CreateClient();

        var response = await client.GetAsync(new Uri(url, UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Too_many_coins_at_once_is_a_bad_request()
    {
        await using var app = App();
        using var client = app.CreateClient();
        var symbols = string.Join(',', Enumerable.Range(0, PortfolioEndpoints.MaxHistorySymbols + 1).Select(i => $"C{i}"));

        var response = await client.GetAsync(new Uri($"/api/prices/history?symbols={symbols}&range=1D", UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_wallet_history_lists_the_saved_days()
    {
        await using var app = App();
        using var client = app.CreateClient();
        var readAt = new DateTimeOffset(2026, 12, 23, 0, 5, 0, TimeSpan.Zero);
        app.Services.GetRequiredService<IWalletHistory>().Add(new WalletDay(new DateOnly(2026, 12, 23), readAt, 99.5m, 15m, [], ["bitvavo"]));

        using var doc = JsonDocument.Parse(await client.GetStringAsync(new Uri("/api/portfolio/history", UriKind.Relative)));

        var day = Assert.Single(doc.RootElement.GetProperty("days").EnumerateArray());
        Assert.Equal((readAt, 99.5m), (day.GetProperty("readAt").GetDateTimeOffset(), day.GetProperty("totalEur").GetDecimal()));
    }

    [Fact]
    public async Task Charts_need_a_login()
    {
        await using var app = App();
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;

        var response = await client.GetAsync(new Uri("/api/prices/history?symbols=BTC&range=1D", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>Two points for every coin except <c>NONE</c>, which has no euro market.</summary>
    private sealed class TwoPointHistory : IPriceHistory
    {
        public Task<IReadOnlyList<PricePoint>> GetHistoryAsync(string symbol, HistoryRange range, CancellationToken ct)
        {
            var now = DateTimeOffset.UtcNow;
            IReadOnlyList<PricePoint> points = symbol == "NONE" ? [] : [new(now.AddHours(-1), 100m), new(now, 110m)];
            return Task.FromResult(points);
        }
    }
}
