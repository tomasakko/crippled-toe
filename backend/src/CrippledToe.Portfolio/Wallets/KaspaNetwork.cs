using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace CrippledToe.Portfolio.Wallets;

/// <summary>Kaspa through the community's public API.</summary>
internal sealed partial class KaspaNetwork(IHttpClientFactory httpClientFactory) : WalletNetwork(httpClientFactory)
{
    private const decimal SompiPerCoin = 100_000_000m;

    public override string Symbol => "KAS";

    public override string Name => "Kaspa";

    protected override IReadOnlyList<Uri> Services { get; } = [new("https://api.kaspa.org/addresses/")];

    public override bool Matches(string address) => AddressPattern().IsMatch(address);

    protected override async Task<decimal> ReadBalanceAsync(Uri service, string address, CancellationToken ct)
    {
        // Built as text: "kaspa:" at the start of a relative address would read as a scheme.
        var answer = await GetAsync<BalanceDto>(new Uri($"{service}{address}/balance"), ct).ConfigureAwait(false);
        return answer.Balance / SompiPerCoin;
    }

    [GeneratedRegex(@"\Akaspa:[02-9ac-hj-np-z]{61,63}\z")]
    private static partial Regex AddressPattern();

    private sealed record BalanceDto([property: JsonRequired] long Balance);
}
