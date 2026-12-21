using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace CrippledToe.Api.Tests;

/// <summary>The API with a test password, JSON files and no background news refresh; every client it creates is signed in.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string Password = "correct horse battery staple";

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder
        .UseSetting("Auth:Password", Password)
        .UseSetting("Database:Mode", "Files")
        .UseSetting("NewsRefresh:Enabled", "false");

    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", SessionToken(this));
    }

    /// <summary>A valid session token for <paramref name="app"/> (or one derived from this factory).</summary>
    internal static string SessionToken(WebApplicationFactory<Program> app) =>
        app.Services.GetRequiredService<SessionTokens>().Issue().Token;
}
