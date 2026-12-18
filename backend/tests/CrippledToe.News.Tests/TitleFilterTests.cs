using CrippledToe.News.Processing;

namespace CrippledToe.News.Tests;

public class TitleFilterTests
{
    private readonly TitleFilter _filter = new(NewsReaderOptions.DefaultBlockedTitlePatterns());

    [Theory]
    [InlineData("Convert 5 CRC (Costa Rican Colón) to KAS (Kaspa)")]
    [InlineData("1 SOL to RTM - Solana to Return To Memes Live Exchange Rate")]
    [InlineData("XRP price at Dec 18, 2026 at 7am EST Crypto Prediction Market")]
    [InlineData("Bitcoin Price Today: BTC live chart")]
    [InlineData("[Sponsored] Best wallet of 2027")]
    public void Blocks_non_news(string title) => Assert.True(_filter.IsBlocked(title));

    [Theory]
    [InlineData("Bitcoin likely to remain subdued next year")]
    [InlineData("Cardano Price Forecast: ADA recovery advances despite mixed signals")]
    [InlineData("Solana sets date for post-quantum signatures")]
    public void Keeps_news(string title) => Assert.False(_filter.IsBlocked(title));
}
