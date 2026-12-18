using CrippledToe.News.Parsing;

namespace CrippledToe.News.Tests;

public class FeedDateTests
{
    [Theory]
    [InlineData("Fri, 18 Dec 2026 11:40:30 +0000", "2026-12-18T11:40:30Z")]
    [InlineData("Fri, 18 Dec 2026 11:40:30 GMT", "2026-12-18T11:40:30Z")]
    [InlineData("Fri, 18 Dec 2026 06:40:30 EST", "2026-12-18T11:40:30Z")]
    [InlineData("Fri, 18 Dec 2026 12:40:30 +0100", "2026-12-18T11:40:30Z")]
    [InlineData("18 Dec 2026 11:40 UT", "2026-12-18T11:40:00Z")]
    [InlineData("Fri, 8 Dec 26 11:40:30 GMT", "2026-12-08T11:40:30Z")]
    [InlineData("2026-12-18T11:40:30Z", "2026-12-18T11:40:30Z")]
    [InlineData("2026-12-18T12:40:30+01:00", "2026-12-18T11:40:30Z")]
    public void Parses_rss_and_iso_dates(string input, string expected)
    {
        Assert.Equal(DateTimeOffset.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), FeedDate.TryParse(input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("yesterday")]
    public void Unreadable_dates_are_null(string? input) => Assert.Null(FeedDate.TryParse(input));
}
