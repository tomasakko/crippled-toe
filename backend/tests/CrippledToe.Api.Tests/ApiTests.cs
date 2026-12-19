using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CrippledToe.Api.Tests;

public sealed class ApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Health_returns_healthy()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/health", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Info_returns_name_and_version()
    {
        using var client = factory.CreateClient();

        var info = await client.GetFromJsonAsync<ApiInfo>(new Uri("/api/info", UriKind.Relative));

        Assert.NotNull(info);
        Assert.Equal("Crippled Toe API", info.Name);
        Assert.False(string.IsNullOrWhiteSpace(info.Version));
    }

    [Fact]
    public async Task Unknown_route_returns_problem_details()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/nope", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public void News_reader_is_registered()
    {
        Assert.NotNull(factory.Services.GetService(typeof(CrippledToe.News.INewsReader)));
    }

    [Fact]
    public async Task Portfolio_without_a_key_says_bitvavo_is_not_connected()
    {
        using var app = factory.WithWebHostBuilder(b => b
            .UseSetting("Exchanges:Bitvavo:ApiKey", "")
            .UseSetting("Exchanges:Bitvavo:ApiSecret", ""));
        using var client = app.CreateClient();

        var json = await client.GetStringAsync(new Uri("/api/portfolio", UriKind.Relative));

        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Equal("EUR", root.GetProperty("currency").GetString());
        Assert.Equal(0, root.GetProperty("holdings").GetArrayLength());
        var bitvavo = root.GetProperty("exchanges")[0];
        Assert.Equal("bitvavo", bitvavo.GetProperty("id").GetString());
        Assert.Equal("notConfigured", bitvavo.GetProperty("state").GetString());
    }
}
