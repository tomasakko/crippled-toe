using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using CrippledToe.Portfolio.Exchanges;

namespace CrippledToe.Portfolio.Wallets;

/// <summary>Ethereum through public nodes. Counts ETH only, not tokens or staked ETH.</summary>
internal sealed partial class EthereumNetwork(IHttpClientFactory httpClientFactory) : WalletNetwork(httpClientFactory)
{
    private const decimal WeiPerCoin = 1_000_000_000_000_000_000m;

    public override string Symbol => "ETH";

    public override string Name => "Ethereum";

    protected override IReadOnlyList<Uri> Services { get; } =
        [new("https://ethereum-rpc.publicnode.com"), new("https://eth.drpc.org")];

    public override bool Matches(string address) => AddressPattern().IsMatch(address);

    protected override async Task<decimal> ReadBalanceAsync(Uri service, string address, CancellationToken ct)
    {
        var question = new { jsonrpc = "2.0", id = 1, method = "eth_getBalance", @params = new[] { address, "latest" } };
        var answer = await PostAsync<AnswerDto>(service, question, ct).ConfigureAwait(false);
        return ParseWei(answer.Result) is { } wei
            ? wei / WeiPerCoin
            : throw new ExchangeException(ExchangeErrorKind.BadResponse, $"{service.Host} sent an answer we couldn't read.");
    }

    private static decimal? ParseWei(string? hex)
    {
        if (hex is null || !hex.StartsWith("0x", StringComparison.Ordinal)) return null;
        // The leading zero keeps a high first digit from reading as a negative number.
        return BigInteger.TryParse("0" + hex[2..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var wei)
            && wei <= (BigInteger)decimal.MaxValue ? (decimal)wei : null;
    }

    [GeneratedRegex(@"\A0x[0-9a-fA-F]{40}\z")]
    private static partial Regex AddressPattern();

    private sealed record AnswerDto(string? Result);
}
