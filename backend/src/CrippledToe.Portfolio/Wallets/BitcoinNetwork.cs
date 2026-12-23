using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace CrippledToe.Portfolio.Wallets;

/// <summary>Bitcoin through the Esplora API, which mempool.space and Blockstream both run.</summary>
internal sealed partial class BitcoinNetwork(IHttpClientFactory httpClientFactory) : WalletNetwork(httpClientFactory)
{
    private const decimal SatoshiPerCoin = 100_000_000m;

    public override string Symbol => "BTC";

    public override string Name => "Bitcoin";

    protected override IReadOnlyList<Uri> Services { get; } =
        [new("https://mempool.space/api/address/"), new("https://blockstream.info/api/address/")];

    public override bool Matches(string address) => AddressPattern().IsMatch(address);

    protected override async Task<decimal> ReadBalanceAsync(Uri service, string address, CancellationToken ct)
    {
        var answer = await GetAsync<AddressDto>(new Uri(service, address), ct).ConfigureAwait(false);
        // Payments still waiting for a block count too, like in most wallet apps.
        return (answer.Confirmed.Balance + answer.Waiting.Balance) / SatoshiPerCoin;
    }

    [GeneratedRegex(@"\A(?:(?:bc1[02-9ac-hj-np-z]{11,71}|BC1[02-9AC-HJ-NP-Z]{11,71})|[13][1-9A-HJ-NP-Za-km-z]{25,34})\z")]
    private static partial Regex AddressPattern();

    private sealed record AddressDto(
        [property: JsonPropertyName("chain_stats"), JsonRequired] AddressStatsDto Confirmed,
        [property: JsonPropertyName("mempool_stats"), JsonRequired] AddressStatsDto Waiting);

    private sealed record AddressStatsDto(
        [property: JsonPropertyName("funded_txo_sum"), JsonRequired] long Received,
        [property: JsonPropertyName("spent_txo_sum"), JsonRequired] long Spent)
    {
        public long Balance => Received - Spent;
    }
}
