using System.Net;
using System.Text.Json;
using CrippledToe.Portfolio;
using CrippledToe.Portfolio.Exchanges;
using CrippledToe.Portfolio.Years;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace CrippledToe.Api.Tests;

public sealed class YearEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private WebApplicationFactory<Program> App() => TestApps.Simulated(factory).WithWebHostBuilder(b => b
        .ConfigureTestServices(s => s.AddSingleton<IPortfolioService, OneBuy>()));

    private static Uri Path(string path) => new($"/api/portfolio/years{path}", UriKind.Relative);

    [Fact]
    public async Task A_year_lists_its_trades_and_exports_to_excel()
    {
        await using var app = App();
        using var client = app.CreateClient();
        var year = DateTime.Now.Year;

        using var doc = JsonDocument.Parse(await client.GetStringAsync(Path($"/{year}")));
        using var export = await client.GetAsync(Path($"/{year}/export"));

        var trade = Assert.Single(doc.RootElement.GetProperty("trades").EnumerateArray());
        Assert.Equal(("buy", "BTC", 50m), (trade.GetProperty("side").GetString(), trade.GetProperty("symbol").GetString(), trade.GetProperty("totalEur").GetDecimal()));
        Assert.Equal(50_000m, doc.RootElement.GetProperty("coins")[0].GetProperty("averageBuyPriceEur").GetDecimal());
        Assert.Equal(WalletYearExport.MediaType, export.Content.Headers.ContentType!.MediaType);
        Assert.Equal($"crippled-toe-{year}.xlsx", export.Content.Headers.ContentDisposition!.FileName);
        Assert.Equal("PK"u8.ToArray(), (await export.Content.ReadAsByteArrayAsync())[..2]);
    }

    [Theory]
    [InlineData("/3000")]
    [InlineData("/1999")]
    [InlineData("/1999/export")]
    public async Task An_unknown_year_is_not_found(string path)
    {
        await using var app = App();
        using var client = app.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Path(path))).StatusCode);
    }

    [Theory]
    [InlineData("/2026")]
    [InlineData("/2026/export")]
    public async Task A_year_needs_a_login(string path)
    {
        await using var app = App();
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Path(path))).StatusCode);
    }

    private sealed class OneBuy : IPortfolioService
    {
        public Task<PortfolioSnapshot> GetPortfolioAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<TradeHistory> GetTradesAsync(DateTimeOffset from, DateTimeOffset? until, CancellationToken ct) =>
            Task.FromResult(new TradeHistory([new ExchangeTrade(TradeSide.Buy, "BTC", 0.001m, 50m, 0.1m, from, "Bitvavo")], []));
    }
}
