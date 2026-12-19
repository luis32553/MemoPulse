using MemoPulse.Helpers;
using MemoPulse.Models;

namespace MemoPulse_Main.Tests.Models;

public class ReminderTests
{
    [Fact]
    public void OccursOn_WithRepeatDays_MatchesOnlyConfiguredWeekdays()
    {
        var mondayAndWednesday = DayMask.Bit(DayOfWeek.Monday) | DayMask.Bit(DayOfWeek.Wednesday);
        var reminder = new Reminder
        {
            Title = "Standup",
            RepeatDays = mondayAndWednesday,
            DueDate = new DateTime(2026, 6, 4)
        };

        Assert.True(reminder.OccursOn(new DateTime(2026, 6, 1)));
        Assert.False(reminder.OccursOn(new DateTime(2026, 6, 2)));
        Assert.True(reminder.OccursOn(new DateTime(2026, 6, 3)));
        Assert.False(reminder.OccursOn(new DateTime(2026, 6, 4)));
    }

    [Fact]
    public void OccursOn_WithoutRepeatDaysAndWithDueDate_MatchesExactDateOnly()
    {
        var reminder = new Reminder
        {
            Title = "Dentist",
            RepeatDays = 0,
            DueDate = new DateTime(2026, 6, 15, 14, 0, 0)
        };

        Assert.True(reminder.OccursOn(new DateTime(2026, 6, 15, 8, 30, 0)));
        Assert.False(reminder.OccursOn(new DateTime(2026, 6, 16)));
    }

    [Fact]
    public void OccursOn_WithoutRepeatDaysOrDueDate_AlwaysReturnsTrue()
    {
        var reminder = new Reminder { Title = "Any day", RepeatDays = 0, DueDate = null };

        Assert.True(reminder.OccursOn(new DateTime(2026, 1, 1)));
        Assert.True(reminder.OccursOn(new DateTime(2026, 12, 31)));
    }

    [Fact]
    public void IsDoneOn_ComparesCompletionDate()
    {
        var reminder = new Reminder { Title = "Pay bills", CompletedAt = null };
        var day = new DateTime(2026, 6, 10);

        Assert.False(reminder.IsDoneOn(day));

        reminder.CompletedAt = new DateTime(2026, 6, 10, 18, 45, 0);
        Assert.True(reminder.IsDoneOn(day));
        Assert.False(reminder.IsDoneOn(day.AddDays(1)));
    }
}
