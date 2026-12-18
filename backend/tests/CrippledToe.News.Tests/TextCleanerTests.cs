using CrippledToe.News.Parsing;

namespace CrippledToe.News.Tests;

public class TextCleanerTests
{
    [Fact]
    public void Strips_tags_and_collapses_whitespace() =>
        Assert.Equal("A b & c", TextCleaner.ToPlainText("<p>A\n  <b>b</b> &amp;amp; c</p>"));

    [Fact]
    public void Long_summaries_are_cut_at_a_word()
    {
        var summary = TextCleaner.ToSummary(string.Join(' ', Enumerable.Repeat("word", 200)))!;
        Assert.True(summary.Length <= TextCleaner.MaxSummaryLength + 1);
        Assert.EndsWith("word…", summary, StringComparison.Ordinal);
    }

    [Fact]
    public void Empty_summary_is_null() => Assert.Null(TextCleaner.ToSummary("<p> </p>"));
}
