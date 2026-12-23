using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CrippledToe.Api.Tests;

public sealed class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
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
        Assert.True(info.Recommendations);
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

    [Fact]
    public async Task Api_responses_carry_security_headers_and_are_not_cached()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/api/info", UriKind.Relative));

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Requests_for_another_host_name_are_refused()
    {
        // Guards against DNS rebinding: a web page on evil.example that resolves to 127.0.0.1.
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/api/portfolio", UriKind.Relative));
        request.Headers.Host = "evil.example";

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Key_attempts_are_rate_limited()
    {
        using var client = NoKeyApp().CreateClient();
        client.DefaultRequestHeaders.Add("Origin", "http://localhost:3000");
        HttpResponseMessage? last = null;

        for (var i = 0; i < 11; i++)
        {
            last = await client.PutAsync(
                new Uri("/api/exchanges/bitvavo/credentials", UriKind.Relative),
                new StringContent("""{"apiKey":"","apiSecret":""}""", System.Text.Encoding.UTF8, "application/json"));
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, last!.StatusCode);
        Assert.Equal("http://localhost:3000", Assert.Single(last.Headers.GetValues("Access-Control-Allow-Origin"))); // readable for the web app
    }

    [Theory]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2:ffff::9", true)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:3::1", false)]
    [InlineData("203.0.113.7", "::ffff:203.0.113.7", true)]
    [InlineData("203.0.113.7", "203.0.113.8", false)]
    public void Rate_limits_count_an_ipv6_network_as_one_client(string one, string other, bool isSameClient) =>
        Assert.Equal(isSameClient, ApiSecurity.ClientKey(IPAddress.Parse(one)) == ApiSecurity.ClientKey(IPAddress.Parse(other)));

    [Fact]
    public async Task Oversized_requests_are_refused_without_a_login()
    {
        // The limit is Kestrel's, so this needs the real server. A factory of its own: one that serves both ways is not supported.
        await using var app = new ApiFactory();
        app.UseKestrel(0);
        app.StartServer();
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;

        using var response = await client.PostAsJsonAsync(
            new Uri("/api/auth/login", UriKind.Relative), new { password = new string('x', ApiSecurity.MaxRequestBytes) });

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    /// <summary>No configured key, and an empty folder for entered keys.</summary>
    private WebApplicationFactory<Program> NoKeyApp() => factory.WithWebHostBuilder(b => b
        .UseSetting("Exchanges:Bitvavo:ApiKey", "")
        .UseSetting("Exchanges:Bitvavo:ApiSecret", "")
        .UseSetting("Exchanges:DataDirectory", Directory.CreateTempSubdirectory("crippled-toe-api-tests-").FullName));
}
