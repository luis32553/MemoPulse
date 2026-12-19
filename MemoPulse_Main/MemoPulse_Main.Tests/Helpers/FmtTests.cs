using MemoPulse.Helpers;

namespace MemoPulse_Main.Tests.Helpers;

public class FmtTests
{
    [Fact]
    public void Hm_FormatsTimeSpanOrReturnsEmptyForNull()
    {
        Assert.Equal("", Fmt.Hm(null));
        Assert.Equal("08:05", Fmt.Hm(new TimeSpan(8, 5, 0)));
        Assert.Equal("23:59", Fmt.Hm(new TimeSpan(23, 59, 0)));
    }

    [Fact]
    public void TimeAndClock_FormatConsistentTimeOfDay()
    {
        var ts = new TimeSpan(14, 30, 0);
        var dt = new DateTime(2026, 6, 1, 14, 30, 0);

        var expected = dt.ToString("h:mm tt");
        Assert.Equal(expected, Fmt.Time(ts));
        Assert.Equal(expected, Fmt.Clock(dt));
    }

    [Fact]
    public void Window_FormatsStartToEnd()
    {
        var start = new TimeSpan(9, 0, 0);
        var end = new TimeSpan(17, 15, 0);
        Assert.Equal($"{Fmt.Time(start)} to {Fmt.Time(end)}", Fmt.Window(start, end));
    }

    [Fact]
    public void Relative_ReturnsMinutesCeilingOrPassedToday()
    {
        var now = new DateTime(2026, 6, 1, 10, 0, 0);

        Assert.Equal("In 0 min", Fmt.Relative(new TimeSpan(10, 0, 0), now));
        Assert.Equal("In 1 min", Fmt.Relative(new TimeSpan(10, 0, 1), now));
        Assert.Equal("In 45 min", Fmt.Relative(new TimeSpan(10, 45, 0), now));
        Assert.Equal("Passed today", Fmt.Relative(new TimeSpan(9, 59, 59), now));
    }

    [Fact]
    public void Ago_FormatsSecondsMinutesHoursDaysAndFutureClampsToJustNow()
    {
        var now = new DateTime(2026, 6, 10, 12, 0, 0);

        Assert.Equal("Just now", Fmt.Ago(now.AddMinutes(5), now));
        Assert.Equal("Just now", Fmt.Ago(now.AddSeconds(-30), now));
        Assert.Equal("1 min ago", Fmt.Ago(now.AddMinutes(-1), now));
        Assert.Equal("59 min ago", Fmt.Ago(now.AddMinutes(-59), now));
        Assert.Equal("1 hr ago", Fmt.Ago(now.AddMinutes(-60), now));
        Assert.Equal("23 hr ago", Fmt.Ago(now.AddHours(-23), now));
        Assert.Equal("1 day ago", Fmt.Ago(now.AddDays(-1), now));
        Assert.Equal("3 day ago", Fmt.Ago(now.AddDays(-3), now));
    }
}
