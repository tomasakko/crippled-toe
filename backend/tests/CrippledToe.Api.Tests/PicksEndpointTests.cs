using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CrippledToe.News;
using CrippledToe.Picks;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace CrippledToe.Api.Tests;

public sealed class PicksEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Rules = new("/api/rules", UriKind.Relative);

    private WebApplicationFactory<Program> App() => TestApps.Simulated(factory).WithWebHostBuilder(b => b
        .UseSetting("Takes:Source", "Demo")
        .ConfigureTestServices(s => s.AddSingleton<INewsReader, TestApps.OneArticleReader>()));

    [Fact]
    public async Task Information_only_mode_has_no_picks_or_rules()
    {
        await using var app = App().WithWebHostBuilder(b => b.UseSetting("Recommendations:Enabled", "false"));
        using var client = app.CreateClient();

        var info = await client.GetFromJsonAsync<ApiInfo>(new Uri("/api/info", UriKind.Relative));
        Assert.False(info!.Recommendations);
        foreach (var path in new[] { "/api/picks", "/api/picks/history", "/api/rules" })
        {
            using var response = await client.GetAsync(new Uri(path, UriKind.Relative));
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }

    [Fact]
    public async Task Rules_start_as_starter_and_save()
    {
        await using var app = App();
        using var client = app.CreateClient();

        using (var before = JsonDocument.Parse(await client.GetStringAsync(Rules)))
        {
            Assert.False(before.RootElement.GetProperty("isSet").GetBoolean());
            Assert.Equal("starter", before.RootElement.GetProperty("rules").GetProperty("profile").GetString());
            Assert.Equal(500, before.RootElement.GetProperty("riskTaker").GetProperty("budgetEur").GetDecimal());
        }

        using var bad = await client.PutAsJsonAsync(Rules, MoneyRules.Starter with { MaxPerCoinPercent = 0 }, TestApps.Json);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        using var saved = await client.PutAsJsonAsync(Rules, MoneyRules.Starter with { Profile = RulesProfile.Custom, BudgetEur = 150 }, TestApps.Json);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        using var after = JsonDocument.Parse(await client.GetStringAsync(Rules));
        Assert.True(after.RootElement.GetProperty("isSet").GetBoolean());
        Assert.Equal(150, after.RootElement.GetProperty("rules").GetProperty("budgetEur").GetDecimal());
    }

    [Fact]
    public async Task Picks_stay_within_the_budget_and_are_logged()
    {
        await using var app = App();
        using var client = app.CreateClient();

        using var picks = JsonDocument.Parse(await client.GetStringAsync(new Uri("/api/picks", UriKind.Relative)));
        var total = picks.RootElement.GetProperty("suggestedTotalEur").GetDecimal();
        Assert.InRange(total, 0, MoneyRules.Starter.BudgetEur);
        var list = picks.RootElement.GetProperty("picks").EnumerateArray().ToList();
        Assert.NotEmpty(list);
        Assert.All(list, p => Assert.False(p.GetProperty("isHeld").GetBoolean())); // the test wallet is empty

        using var history = JsonDocument.Parse(await client.GetStringAsync(new Uri("/api/picks/history", UriKind.Relative)));
        var buys = list.Count(p => p.GetProperty("action").GetString() == "buy");
        Assert.Equal(buys, history.RootElement.GetProperty("recent").GetArrayLength());
    }

    [Fact]
    public async Task Without_an_ai_take_picks_say_how_to_get_new_coin_ideas()
    {
        await using var app = TestApps.Simulated(factory).WithWebHostBuilder(b => b
            .ConfigureTestServices(s => s.AddSingleton<INewsReader, TestApps.OneArticleReader>()));
        using var client = app.CreateClient();

        using var picks = JsonDocument.Parse(await client.GetStringAsync(new Uri("/api/picks", UriKind.Relative)));

        var warnings = picks.RootElement.GetProperty("warnings").EnumerateArray().Select(w => w.GetString()).ToList();
        Assert.Contains(warnings, w => w!.Contains("Anthropic key", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Picks_need_a_login()
    {
        await using var app = App();
        using var anonymous = app.Server.CreateClient();
        using var response = await anonymous.GetAsync(new Uri("/api/picks", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
