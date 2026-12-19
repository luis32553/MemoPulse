using MemoPulse.Helpers;

namespace MemoPulse_Main.Tests.Helpers;

public class DayMaskTests
{
    [Theory]
    [InlineData(DayOfWeek.Monday, 1)]
    [InlineData(DayOfWeek.Tuesday, 2)]
    [InlineData(DayOfWeek.Wednesday, 4)]
    [InlineData(DayOfWeek.Thursday, 8)]
    [InlineData(DayOfWeek.Friday, 16)]
    [InlineData(DayOfWeek.Saturday, 32)]
    [InlineData(DayOfWeek.Sunday, 64)]
    public void Bit_MapsDayOfWeekToExpectedPowerOfTwo(DayOfWeek day, int expected)
    {
        Assert.Equal(expected, DayMask.Bit(day));
    }

    [Fact]
    public void FromDays_CombinesValidDaysAndIgnoresOutOfRangeValues()
    {
        var mask = DayMask.FromDays(new[] { -1, 0, 2, 6, 7, 99, 0 });
        Assert.Equal(1 | 4 | 64, mask);
    }

    [Fact]
    public void FromDays_EmptyCollection_ReturnsZero()
    {
        Assert.Equal(0, DayMask.FromDays(Array.Empty<int>()));
    }

    [Theory]
    [InlineData(0, "Doesn't repeat")]
    [InlineData(127, "Every day")]
    [InlineData(1, "Every Mon")]
    [InlineData(1 | 4 | 16, "Every Mon, Wed, Fri")]
    [InlineData(32 | 64, "Every Sat, Sun")]
    public void FullLabel_FormatsMaskCorrectly(int mask, string expected)
    {
        Assert.Equal(expected, DayMask.FullLabel(mask));
    }

    [Fact]
    public void FullLabel_IgnoresBitsAboveSix()
    {
        Assert.Equal("Doesn't repeat", DayMask.FullLabel(128));
        Assert.Equal("Every Mon", DayMask.FullLabel(1 | 256));
    }
}
