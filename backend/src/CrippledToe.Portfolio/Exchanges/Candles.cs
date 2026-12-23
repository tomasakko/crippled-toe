namespace CrippledToe.Portfolio.Exchanges;

internal sealed record Candle(DateTimeOffset Start, decimal Close);

/// <summary>Which candles a chart needs, how far back it reaches, and how long they're reused.</summary>
internal sealed record CandlePlan(TimeSpan Interval, TimeSpan Span, TimeSpan CacheDuration)
{
    public static readonly CandlePlan Day = new(TimeSpan.FromMinutes(15), TimeSpan.FromDays(1), TimeSpan.FromMinutes(1));

    /// <summary>Also behind the 1W and 1Y change, so the year chart costs no extra request.</summary>
    public static readonly CandlePlan Year = new(TimeSpan.FromDays(1), TimeSpan.FromDays(365), TimeSpan.FromMinutes(30));

    private static readonly CandlePlan Week = new(TimeSpan.FromHours(1), TimeSpan.FromDays(7), TimeSpan.FromMinutes(5));
    private static readonly CandlePlan Month = new(TimeSpan.FromHours(4), TimeSpan.FromDays(30), TimeSpan.FromMinutes(15));

    // A few extra, so the price at the very start of the span is there too.
    private const int Slack = 3;

    public int Count => (int)(Span / Interval) + Slack;

    public static CandlePlan For(HistoryRange range) => range switch
    {
        HistoryRange.Day => Day,
        HistoryRange.Week => Week,
        HistoryRange.Month => Month,
        _ => Year,
    };
}

/// <summary>What the price sources read from candles, newest first.</summary>
internal static class Candles
{
    public static IReadOnlyList<PricePoint> ToHistory(IReadOnlyList<Candle> newestFirst, CandlePlan plan, DateTimeOffset now) =>
        [.. newestFirst
            .Where(c => c.Start >= now - plan.Span && c.Close > 0)
            .OrderBy(c => c.Start)
            .Select(c => new PricePoint(c.Start, c.Close))];

    /// <summary>
    /// How far <paramref name="price"/> moved since <paramref name="ago"/>, or null when the candles don't
    /// reach that far back (a coin listed recently).
    /// </summary>
    public static decimal? ChangeSince(IReadOnlyList<Candle> newestFirst, CandlePlan plan, TimeSpan ago, decimal price, DateTimeOffset now)
    {
        // The newest candle that had ended by then; without trades an exchange may skip candles.
        var then = newestFirst.FirstOrDefault(c => c.Start + plan.Interval <= now - ago);
        return PercentChange(then?.Close, price);
    }

    public static decimal? PercentChange(decimal? then, decimal now) =>
        then is { } t && t > 0 ? Math.Round((now - t) / t * 100m, 2) : null;
}
