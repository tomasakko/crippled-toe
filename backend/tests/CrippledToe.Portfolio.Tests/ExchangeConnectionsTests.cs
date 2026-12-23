using System.Net;
using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.DependencyInjection;

namespace CrippledToe.Portfolio.Tests;

public sealed class ExchangeConnectionsTests
{
    private static readonly ExchangeCredentials EnteredKey = new("entered-key", "entered-secret");

    private static FakeBitvavoHandler Account() => new FakeBitvavoHandler()
        .On("balance", """[{"symbol":"EUR","available":"10","inOrder":"0"}]""")
        .On("stakingBalance", "[]");

    [Fact]
    public async Task Connect_checks_the_key_then_the_portfolio_uses_it()
    {
        var handler = Account();
        await using var sp = FakeBitvavo.Services(handler, withKey: false);

        await sp.GetRequiredService<IExchangeConnections>().ConnectAsync("bitvavo", EnteredKey, CancellationToken.None);
        var snapshot = await sp.GetRequiredService<IPortfolioService>().GetPortfolioAsync(CancellationToken.None);

        Assert.Equal(ExchangeState.Connected, snapshot.Exchanges.Single(e => e.Id == "bitvavo").State);
        Assert.Equal(10m, snapshot.CashEur);
        Assert.All(handler.Requests, r => Assert.Equal("entered-key", r.Headers.GetValues("Bitvavo-Access-Key").Single()));
    }

    [Fact]
    public async Task A_rejected_key_is_not_stored()
    {
        var handler = new FakeBitvavoHandler().On("balance", """{"errorCode":309,"error":"The signature is invalid."}""", HttpStatusCode.Forbidden);
        await using var sp = FakeBitvavo.Services(handler, withKey: false);

        var ex = await Assert.ThrowsAsync<ExchangeException>(() =>
            sp.GetRequiredService<IExchangeConnections>().ConnectAsync("bitvavo", EnteredKey, CancellationToken.None));

        Assert.Equal(ExchangeErrorKind.Unauthorized, ex.Kind);
        Assert.Null(sp.GetRequiredService<IExchangeCredentialStore>().Find("bitvavo"));
    }

    [Fact]
    public async Task Entered_key_wins_over_configuration_and_disconnect_falls_back()
    {
        var handler = Account();
        await using var sp = FakeBitvavo.Services(handler, withKey: true);
        var connections = sp.GetRequiredService<IExchangeConnections>();

        await connections.ConnectAsync("bitvavo", EnteredKey, CancellationToken.None);
        handler.Requests.Clear();
        await sp.GetRequiredService<IPortfolioService>().GetPortfolioAsync(CancellationToken.None);
        Assert.Equal("entered-key", handler.Requests[0].Headers.GetValues("Bitvavo-Access-Key").Single());

        Assert.True(connections.Disconnect("bitvavo"));
        handler.Requests.Clear();
        await sp.GetRequiredService<IPortfolioService>().GetPortfolioAsync(CancellationToken.None);
        Assert.Equal("test-key", handler.Requests[0].Headers.GetValues("Bitvavo-Access-Key").Single());
        Assert.False(connections.Disconnect("bitvavo"));
    }

    [Fact]
    public async Task Stored_key_is_encrypted_on_disk_and_survives_a_restart()
    {
        var directory = FakeBitvavo.TempDirectory();
        await using (var first = FakeBitvavo.Services(Account(), withKey: false, dataDirectory: directory))
        {
            await first.GetRequiredService<IExchangeConnections>().ConnectAsync("bitvavo", EnteredKey, CancellationToken.None);
        }

        var onDisk = await File.ReadAllTextAsync(Path.Combine(directory, "exchange-credentials.json"));
        Assert.DoesNotContain("entered-key", onDisk, StringComparison.Ordinal);
        Assert.DoesNotContain("entered-secret", onDisk, StringComparison.Ordinal);

        await using var second = FakeBitvavo.Services(Account(), withKey: false, dataDirectory: directory);
        Assert.Equal(EnteredKey, second.GetRequiredService<IExchangeCredentialStore>().Find("bitvavo"));
    }

    [Fact]
    public async Task A_damaged_key_file_reads_as_not_connected()
    {
        var directory = FakeBitvavo.TempDirectory();
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(Path.Combine(directory, "exchange-credentials.json"), "{ not json");
        await using var sp = FakeBitvavo.Services(Account(), withKey: false, dataDirectory: directory);

        var snapshot = await sp.GetRequiredService<IPortfolioService>().GetPortfolioAsync(CancellationToken.None);

        Assert.Equal(ExchangeState.NotConfigured, snapshot.Exchanges.Single(e => e.Id == "bitvavo").State);
    }

    [Theory]
    [InlineData("", "secret")]
    [InlineData("key with spaces", "secret")]
    [InlineData("key", "")]
    [InlineData("key", null)]
    [InlineData("key\nwith a line break", "secret")]
    [InlineData("key", "secret\u0000")]
    public void Malformed_keys_are_refused(string? apiKey, string? apiSecret) =>
        Assert.NotNull(ExchangeCredentials.Problem(apiKey, apiSecret));

    [Fact]
    public void Credentials_never_print_the_secret() =>
        Assert.DoesNotContain("entered", EnteredKey.ToString(), StringComparison.Ordinal);
}
