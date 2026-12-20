using System.Threading.Channels;
using CrippledToe.Portfolio.Exchanges;
using CrippledToe.Portfolio.Live;
using CrippledToe.Core;
using Microsoft.Extensions.Options;

namespace CrippledToe.Alerts.Tests;

internal sealed class FakePrices : IPriceSource, ILivePrices
{
    public Dictionary<string, decimal> Now { get; } = new(StringComparer.Ordinal);
    public IReadOnlySet<string> Watched { get; private set; } = new HashSet<string>();
    public bool Down { get; set; }

    public Task<IReadOnlyDictionary<string, CoinQuote>> GetQuotesAsync(IReadOnlyCollection<string> symbols, CancellationToken ct)
    {
        if (Down) throw new ExchangeException("Bitvavo is down.");
        IReadOnlyDictionary<string, CoinQuote> quotes = symbols.Where(Now.ContainsKey)
            .ToDictionary(s => s, s => new CoinQuote(s, s, Now[s], null, null, null));
        return Task.FromResult(quotes);
    }

    public WatchResult Watch(string watcherId, IReadOnlyCollection<string> symbols)
    {
        Watched = symbols.ToHashSet();
        return new WatchResult(Watched, []);
    }

    public void Unwatch(string watcherId) => Watched = new HashSet<string>();

    public PriceTick? Latest(string symbol) =>
        Now.TryGetValue(symbol, out var price) ? new PriceTick(symbol, price, null, DateTimeOffset.UnixEpoch) : null;

    public ChannelReader<PriceTick> Changes => Channel.CreateUnbounded<PriceTick>().Reader;
}

internal static class TestStorage
{
    public static IOptions<StorageOptions> TempDirectory() =>
        Options.Create(new StorageOptions { DataDirectory = Directory.CreateTempSubdirectory("crippled-toe-alerts-").FullName });
}
