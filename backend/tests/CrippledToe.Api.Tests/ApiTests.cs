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
        using var client = NoKeyApp().CreateClient();

        var json = await client.GetStringAsync(new Uri("/api/portfolio", UriKind.Relative));

        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Equal("EUR", root.GetProperty("currency").GetString());
        Assert.Equal(0, root.GetProperty("holdings").GetArrayLength());
        var bitvavo = root.GetProperty("exchanges")[0];
        Assert.Equal("bitvavo", bitvavo.GetProperty("id").GetString());
        Assert.Equal("notConfigured", bitvavo.GetProperty("state").GetString());
    }

    [Theory]
    [InlineData("""{"apiKey":"","apiSecret":"x"}""")]
    [InlineData("""{"apiKey":"has spaces","apiSecret":"x"}""")]
    public async Task Connect_refuses_malformed_keys_without_calling_bitvavo(string body)
    {
        using var client = NoKeyApp().CreateClient();

        var response = await client.PutAsync(
            new Uri("/api/exchanges/bitvavo/credentials", UriKind.Relative),
            new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Unknown_exchange_is_not_found()
    {
        using var client = NoKeyApp().CreateClient();

        var response = await client.DeleteAsync(new Uri("/api/exchanges/nope/credentials", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Disconnect_without_a_stored_key_is_fine()
    {
        using var client = NoKeyApp().CreateClient();

        var response = await client.DeleteAsync(new Uri("/api/exchanges/bitvavo/credentials", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    /// <summary>No configured key, and an empty folder for entered keys.</summary>
    private WebApplicationFactory<Program> NoKeyApp() => factory.WithWebHostBuilder(b => b
        .UseSetting("Exchanges:Bitvavo:ApiKey", "")
        .UseSetting("Exchanges:Bitvavo:ApiSecret", "")
        .UseSetting("Exchanges:DataDirectory", Directory.CreateTempSubdirectory("crippled-toe-api-tests-").FullName));
}
