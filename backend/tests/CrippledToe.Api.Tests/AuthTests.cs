using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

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

    [Theory]
    [InlineData(null, HttpStatusCode.OK)]
    [InlineData("203.0.113.7", HttpStatusCode.Unauthorized)]
    public async Task Setup_mode_sees_the_real_client_behind_a_local_proxy(string? forwardedFor, HttpStatusCode expected)
    {
        await using var setup = factory.WithWebHostBuilder(b => b
            .UseSetting("Auth:Password", "")
            .ConfigureTestServices(s => s.AddSingleton<IStartupFilter, LoopbackConnection>()));
        using var client = setup.Server.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/api/push", UriKind.Relative));
        if (forwardedFor is not null) request.Headers.Add("X-Forwarded-For", forwardedFor);

        Assert.Equal(expected, (await client.SendAsync(request)).StatusCode);
    }

    [Theory]
    [InlineData("http://localhost:3000", HttpStatusCode.OK)]
    [InlineData("https://evil.example", HttpStatusCode.Unauthorized)]
    [InlineData("null", HttpStatusCode.Unauthorized)]
    public async Task Setup_mode_refuses_other_websites_on_the_price_hub(string origin, HttpStatusCode expected)
    {
        await using var setup = factory.WithWebHostBuilder(b => b
            .UseSetting("Auth:Password", "")
            .ConfigureTestServices(s => s.AddSingleton<IStartupFilter, LoopbackConnection>()));
        using var client = setup.Server.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(PriceHub.Path + "/negotiate?negotiateVersion=1", UriKind.Relative));
        request.Headers.Add("Origin", origin);

        Assert.Equal(expected, (await client.SendAsync(request)).StatusCode);
    }

    /// <summary>Makes every test request come from this machine, as it does from a proxy in front of the backend.</summary>
    private sealed class LoopbackConnection : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Loopback;
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
