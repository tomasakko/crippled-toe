using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CrippledToe.Api.Tests;

public sealed class AuthTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Login = new("/api/auth/login", UriKind.Relative);
    private static readonly Uri Portfolio = new("/api/portfolio", UriKind.Relative);

    private HttpClient Anonymous() => factory.Server.CreateClient();

    [Theory]
    [InlineData("/api/portfolio")]
    [InlineData("/api/alerts")]
    [InlineData("/api/news/BTC")]
    [InlineData("/api/push")]
    public async Task Api_needs_a_login(string path)
    {
        using var client = Anonymous();

        var response = await client.GetAsync(new Uri(path, UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/api/info")]
    [InlineData("/api/auth/status")]
    public async Task Health_info_and_login_status_stay_open(string path)
    {
        using var client = Anonymous();

        var response = await client.GetAsync(new Uri(path, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Right_password_gives_a_token_that_opens_the_api()
    {
        using var client = Anonymous();

        var login = await client.PostAsJsonAsync(Login, new { password = ApiFactory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var body = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var token = body.RootElement.GetProperty("token").GetString();

        using var request = new HttpRequestMessage(HttpMethod.Get, Portfolio);
        request.Headers.Authorization = new("Bearer", token);
        Assert.NotEqual(HttpStatusCode.Unauthorized, (await client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Wrong_password_and_forged_tokens_are_refused()
    {
        using var client = Anonymous();

        var login = await client.PostAsJsonAsync(Login, new { password = "nope" });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);

        using var request = new HttpRequestMessage(HttpMethod.Get, Portfolio);
        request.Headers.Authorization = new("Bearer", "made-up");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Changing_the_password_signs_old_tokens_out()
    {
        var token = ApiFactory.SessionToken(factory);
        await using var changed = factory.WithWebHostBuilder(b => b.UseSetting("Auth:Password", "a new password"));
        using var client = changed.Server.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, Portfolio);
        request.Headers.Authorization = new("Bearer", token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Without_a_password_only_this_machine_gets_in()
    {
        await using var setup = factory.WithWebHostBuilder(b => b.UseSetting("Auth:Password", ""));
        using var client = setup.Server.CreateClient(); // the test server has no remote address, so it isn't loopback

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Portfolio)).StatusCode);
        var login = await client.PostAsJsonAsync(Login, new { password = "anything" });
        Assert.Equal(HttpStatusCode.Conflict, login.StatusCode);
    }
}
