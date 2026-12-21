using System.Net;
using CrippledToe.Portfolio.Bitvavo;
using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.DependencyInjection;

namespace CrippledToe.Portfolio.Tests;

public sealed class BitvavoClientTests
{
    private static readonly ExchangeCredentials Key = new("test-key", "test-secret");

    [Fact]
    public void Signature_matches_hmac_sha256_hex_of_timestamp_method_and_path()
    {
        // Expected value computed separately: hmac.new(b"test-secret", b"1700000000000GET/v2/balance", sha256).hexdigest()
        Assert.Equal(
            "3966a420aff1d4a3e7f5de57ce3085e6e62b50b8e0ed47d4aded4ff1ddbf8118",
            BitvavoSigner.Sign("test-secret", 1700000000000, "GET", "/v2/balance"));
    }

    [Fact]
    public async Task Private_calls_are_signed_and_public_calls_are_not()
    {
        var handler = new FakeBitvavoHandler().On("balance", "[]").On("assets", "[]");
        await using var sp = FakeBitvavo.Services(handler);
        var client = sp.GetRequiredService<BitvavoClient>();

        await client.GetBalanceAsync(Key, CancellationToken.None);
        await client.GetAssetsAsync(CancellationToken.None);

        var signed = handler.Requests[0];
        var timestamp = FakeBitvavo.Now.ToUnixTimeMilliseconds();
        Assert.Equal("https://api.bitvavo.com/v2/balance", signed.RequestUri!.ToString());
        Assert.Equal("test-key", signed.Headers.GetValues("Bitvavo-Access-Key").Single());
        Assert.Equal(timestamp.ToString(System.Globalization.CultureInfo.InvariantCulture), signed.Headers.GetValues("Bitvavo-Access-Timestamp").Single());
        Assert.Equal(BitvavoSigner.Sign("test-secret", timestamp, "GET", "/v2/balance"), signed.Headers.GetValues("Bitvavo-Access-Signature").Single());
        Assert.False(handler.Requests[1].Headers.Contains("Bitvavo-Access-Key"));
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, """{"errorCode":309,"error":"The signature is invalid."}""", ExchangeErrorKind.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden, """{"errorCode":300,"error":"Authentication is required for this endpoint."}""", ExchangeErrorKind.Unauthorized)]
    [InlineData(HttpStatusCode.TooManyRequests, """{"errorCode":110,"error":"Rate limit exceeded."}""", ExchangeErrorKind.RateLimited)]
    [InlineData(HttpStatusCode.BadGateway, "<html>bad gateway</html>", ExchangeErrorKind.Unavailable)]
    public async Task Errors_become_exchange_exceptions(HttpStatusCode status, string body, ExchangeErrorKind kind)
    {
        var handler = new FakeBitvavoHandler().On("balance", body, status);
        await using var sp = FakeBitvavo.Services(handler);
        var client = sp.GetRequiredService<BitvavoClient>();

        var ex = await Assert.ThrowsAsync<ExchangeException>(() => client.GetBalanceAsync(Key, CancellationToken.None));

        Assert.Equal(kind, ex.Kind);
        Assert.DoesNotContain("test-secret", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Candles_are_read_from_arrays()
    {
        var day = TimeSpan.FromDays(1);
        var handler = new FakeBitvavoHandler().On("BTC-EUR/candles", FakeBitvavo.Candles((FakeBitvavo.Now - day, 42915m), (FakeBitvavo.Now - 2 * day, 42845m)));
        await using var sp = FakeBitvavo.Services(handler);

        var candles = await sp.GetRequiredService<BitvavoClient>().GetCandlesAsync("BTC-EUR", "1d", 2, CancellationToken.None);

        Assert.Equal([42915m, 42845m], candles.Select(c => c.Close));
        Assert.Contains("interval=1d", handler.Requests[0].RequestUri!.Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Candles_with_numbers_instead_of_strings_or_junk_rows_still_read()
    {
        var start = FakeBitvavo.Now.AddDays(-1).ToUnixTimeMilliseconds();
        var body = $$"""[[{{start}}, 1, 2, 3, 42915.5, 9], ["oops"], [null, "1", "2", "3", "4", "5"]]""";
        var handler = new FakeBitvavoHandler().On("BTC-EUR/candles", body);
        await using var sp = FakeBitvavo.Services(handler);

        var candles = await sp.GetRequiredService<BitvavoClient>().GetCandlesAsync("BTC-EUR", "1d", 3, CancellationToken.None);

        Assert.Equal([42915.5m], candles.Select(c => c.Close));
    }
}
