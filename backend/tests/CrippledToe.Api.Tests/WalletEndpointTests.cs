using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CrippledToe.Portfolio.Exchanges;
using CrippledToe.Portfolio.Wallets;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace CrippledToe.Api.Tests;

public sealed class WalletEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Wallets = new("/api/wallets", UriKind.Relative);

    [Fact]
    public async Task Addresses_can_be_added_listed_and_removed()
    {
        await using var app = TestApps.Simulated(factory).WithWebHostBuilder(b =>
            b.ConfigureTestServices(s => s.AddSingleton<IWalletAddresses, FakeAddresses>()));
        using var client = app.CreateClient();

        var created = await client.PostAsJsonAsync(Wallets, new { address = "good", name = "Ledger" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        using var list = JsonDocument.Parse(await client.GetStringAsync(Wallets));
        var wallet = list.RootElement[0];
        Assert.Equal(("BTC", "Ledger", 0.5m), (wallet.GetProperty("symbol").GetString(), wallet.GetProperty("name").GetString(), wallet.GetProperty("amount").GetDecimal()));

        var one = new Uri($"/api/wallets/{wallet.GetProperty("id").GetString()}", UriKind.Relative);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(one)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync(one)).StatusCode);
    }

    [Fact]
    public async Task Text_that_is_no_address_is_refused_with_a_reason()
    {
        await using var app = TestApps.Simulated(factory);
        using var client = app.CreateClient();

        var response = await client.PostAsJsonAsync(Wallets, new { address = "not an address" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Contains("not a Bitcoin, Ethereum or Kaspa address", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Addresses_need_a_login()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Wallets)).StatusCode);
    }

    private sealed class FakeAddresses : IWalletAddresses
    {
        private readonly List<WalletAddressBalance> _all = [];

        public Task<IReadOnlyList<WalletAddressBalance>> ListAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<WalletAddressBalance>>(_all);

        public Task<WalletAddressBalance> AddAsync(string? address, string? name, CancellationToken ct)
        {
            var added = new WalletAddressBalance(Guid.NewGuid(), "BTC", address!, name!, 0.5m);
            _all.Add(added);
            return Task.FromResult(added);
        }

        public bool Remove(Guid id) => _all.RemoveAll(a => a.Id == id) > 0;
    }
}
