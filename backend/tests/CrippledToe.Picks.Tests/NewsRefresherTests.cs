using CrippledToe.News.Takes;
using CrippledToe.Portfolio;
using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace CrippledToe.Picks.Tests;

public sealed class NewsRefresherTests
{
    private sealed class RecordingNews(params string[] failing) : ICoinNews
    {
        public List<string> Refreshed { get; } = [];

        public Task<CoinNews> GetAsync(string symbol, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<CoinNews> RefreshAsync(string symbol, CancellationToken ct = default)
        {
            Refreshed.Add(symbol);
            if (failing.Contains(symbol)) throw new HttpRequestException("feeds down");
            return Task.FromResult(new CoinNews(symbol, symbol, DateTimeOffset.UnixEpoch, [], new TakeResult(TakeState.NoNews)));
        }
    }

    private sealed class Wallet(ExchangeException? error = null, params string[] held) : IPortfolioService
    {
        public Task<PortfolioSnapshot> GetPortfolioAsync(CancellationToken ct) => error is not null
            ? throw error
            : Task.FromResult(new PortfolioSnapshot("EUR", DateTimeOffset.UnixEpoch, 0, 0,
                [.. held.Select(s => new HoldingDto(s, s, 1, 1, 0, 0, 10, 10, null, null, null, ["bitvavo"]))], [], []));

        public Task<TradeHistory> GetTradesAsync(DateTimeOffset from, DateTimeOffset? until, CancellationToken ct) => throw new NotSupportedException();
    }

    private static NewsRefresher Refresher(ICoinNews news, IPortfolioService wallet) =>
        new(news, wallet, Options.Create(new NewsRefreshOptions()), new FakeTimeProvider(), NullLogger<NewsRefresher>.Instance);

    [Fact]
    public async Task Refreshes_your_coins_first_then_the_well_known_ones_and_goes_on_past_a_failure()
    {
        var news = new RecordingNews("BTC");

        await Refresher(news, new Wallet(null, "KAS", "BTC")).RunOnceAsync(CancellationToken.None);

        Assert.Equal(PicksService.CoinsToRead(["KAS", "BTC"]), news.Refreshed);
        Assert.Equal(["KAS", "BTC", "ETH"], news.Refreshed.Take(3));
    }

    [Fact]
    public async Task An_unreadable_wallet_still_refreshes_the_well_known_coins()
    {
        var news = new RecordingNews();

        await Refresher(news, new Wallet(new ExchangeException("Bitvavo is down"))).RunOnceAsync(CancellationToken.None);

        Assert.Equal(PicksService.CoinsToRead([]), news.Refreshed);
        Assert.Contains("BTC", news.Refreshed);
    }
}
