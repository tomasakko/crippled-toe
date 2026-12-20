using System.Net;
using System.Text.Json;
using CrippledToe.News;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace CrippledToe.Api.Tests;

public sealed class NewsEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private WebApplicationFactory<Program> DemoApp() => factory.WithWebHostBuilder(b => b
        .UseSetting("Takes:Source", "Demo")
        .ConfigureTestServices(s => s.AddSingleton<INewsReader, TestApps.OneArticleReader>()));

    [Fact]
    public async Task Coin_news_has_articles_and_a_take()
    {
        await using var app = DemoApp();
        using var client = app.CreateClient();

        using var doc = JsonDocument.Parse(await client.GetStringAsync(new Uri("/api/news/btc", UriKind.Relative)));

        var root = doc.RootElement;
        Assert.Equal("BTC", root.GetProperty("symbol").GetString());
        Assert.Equal("Bitcoin", root.GetProperty("name").GetString());
        Assert.Equal("Decrypt", root.GetProperty("articles")[0].GetProperty("source").GetString());
        var take = root.GetProperty("take");
        Assert.Equal("ready", take.GetProperty("state").GetString());
        Assert.Equal("positive", take.GetProperty("take").GetProperty("sentiment").GetString());
    }

    [Fact]
    public async Task Something_that_is_not_a_ticker_is_a_bad_request()
    {
        await using var app = DemoApp();
        using var client = app.CreateClient();

        var response = await client.GetAsync(new Uri("/api/news/%3Cscript%3E", UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
