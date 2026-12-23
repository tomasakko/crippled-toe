using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CrippledToe.Api.Tests;

public sealed class WebAppTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task The_web_app_loads_without_a_login_and_only_the_api_needs_one()
    {
        await using var app = WithWebApp();
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;

        using var page = await client.GetAsync(new Uri("/", UriKind.Relative));

        Assert.Equal("<title>Crippled Toe</title>", await page.Content.ReadAsStringAsync());
        Assert.Contains("script-src 'self'", page.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        Assert.Equal("no-cache", page.Headers.CacheControl!.ToString());
        using var alerts = await client.GetAsync(new Uri("/api/alerts", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Unauthorized, alerts.StatusCode);
    }

    [Fact]
    public async Task Files_are_compressed_and_api_answers_are_not()
    {
        await using var app = WithWebApp();
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.AcceptEncoding.Add(new StringWithQualityHeaderValue("br"));

        using var script = await client.GetAsync(new Uri("/main.dart.js", UriKind.Relative));
        using var info = await client.GetAsync(new Uri("/api/info", UriKind.Relative));

        Assert.Equal(["br"], script.Content.Headers.ContentEncoding);
        Assert.Empty(info.Content.Headers.ContentEncoding);
        Assert.Contains("default-src 'none'", info.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
    }

    private WebApplicationFactory<Program> WithWebApp()
    {
        var folder = Directory.CreateTempSubdirectory("crippled-toe-web-").FullName;
        File.WriteAllText(Path.Combine(folder, "index.html"), "<title>Crippled Toe</title>");
        File.WriteAllText(Path.Combine(folder, "main.dart.js"), new string('/', 5000));
        return factory.WithWebHostBuilder(b => b.UseWebRoot(folder));
    }
}
