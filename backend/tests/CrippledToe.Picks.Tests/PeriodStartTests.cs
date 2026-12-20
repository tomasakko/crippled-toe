using Microsoft.Extensions.Time.Testing;

namespace CrippledToe.Picks.Tests;

public class PeriodStartTests
{
    [Theory]
    [InlineData(BudgetPeriod.Month, "2026-11-30T23:00:00Z")] // 1 Dec, midnight in Amsterdam
    [InlineData(BudgetPeriod.Week, "2026-12-13T23:00:00Z")] // Monday 14 Dec
    public void Starts_at_local_midnight(BudgetPeriod period, string expectedUtc)
    {
        // Sunday 20 Dec, 23:30 in Amsterdam: still the week that began on Monday 14 Dec.
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 20, 22, 30, 0, TimeSpan.Zero));
        clock.SetLocalTimeZone(TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam"));

        var start = PicksService.PeriodStart(period, clock);

        Assert.Equal(DateTimeOffset.Parse(expectedUtc, System.Globalization.CultureInfo.InvariantCulture), start);
    }
}
