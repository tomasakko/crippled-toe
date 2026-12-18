using CrippledToe.News.Processing;

namespace CrippledToe.News.Tests;

public class CoinTaggerTests
{
    private readonly CoinTagger _tagger = new(KnownCoins.All);

    [Theory]
    [InlineData("Bitcoin's rally stalls", "BTC")]
    [InlineData("why BITCOIN fell", "BTC")]
    [InlineData("Traders pile into $SOL", "SOL")]
    [InlineData("ADA price forecast", "ADA")]
    [InlineData("Ether reclaims No. 2 spot", "ETH")]
    [InlineData("Ethereum-based apps grow", "ETH")]
    [InlineData("Ripple's CEO speaks", "XRP")]
    public void Finds_coin(string text, string symbol) => Assert.Contains(symbol, _tagger.Tag(text));

    [Theory]
    [InlineData("Canada passes new rules")]          // "ada" inside a word
    [InlineData("an ada lovelace tribute")]          // lower-case ticker
    [InlineData("Tether mints more USDT")]           // "Ether" inside a word
    [InlineData("Solar power for miners")]           // "Sol" inside a word
    [InlineData("sol y sombra")]                     // lower-case ticker
    public void Ignores_lookalikes(string text) => Assert.Empty(_tagger.Tag(text));

    [Fact]
    public void Finds_several_coins_across_texts() =>
        Assert.Equal(["BTC", "ETH", "XRP"], _tagger.Tag("Bitcoin, Ethereum slip", null, "XRP holds"));
}
