using MemoPulse.Helpers;
using MemoPulse.Models;
using MemoPulse.ViewModels;

namespace MemoPulse_Main.Tests.ViewModels;

public class ViewModelsTests
{
    [Fact]
    public void ReminderEditVm_From_CopiesFieldsAndComputesUseWindowAndDays()
    {
        var place = new Place { Id = 4, Name = "Home" };
        var reminder = new Reminder
        {
            Id = 12,
            Title = "Lock door",
            Notes = "Back patio too",
            TriggerType = TriggerType.Place,
            PlaceId = 4,
            Place = place,
            Direction = Direction.Leave,
            Time = new TimeSpan(22, 0, 0),
            DueDate = new DateTime(2026, 6, 1),
            WindowStart = new TimeSpan(18, 0, 0),
            WindowEnd = new TimeSpan(23, 0, 0),
            RepeatDays = DayMask.Bit(DayOfWeek.Monday) | DayMask.Bit(DayOfWeek.Friday),
            Priority = Priority.High
        };

        var vm = ReminderEditVm.From(reminder);

        Assert.Equal(12, vm.Id);
        Assert.Equal("Lock door", vm.Title);
        Assert.Equal("Back patio too", vm.Notes);
        Assert.Equal(TriggerType.Place, vm.TriggerType);
        Assert.Equal(4, vm.PlaceId);
        Assert.Same(place, vm.Place);
        Assert.Equal(Direction.Leave, vm.Direction);
        Assert.Equal(new TimeSpan(22, 0, 0), vm.Time);
        Assert.Equal(new DateTime(2026, 6, 1), vm.DueDate);
        Assert.True(vm.UseWindow);
        Assert.Equal(new TimeSpan(18, 0, 0), vm.WindowStart);
        Assert.Equal(new TimeSpan(23, 0, 0), vm.WindowEnd);
        Assert.Equal(new[] { 0, 4 }, vm.Days);
        Assert.Equal(Priority.High, vm.Priority);
    }

    [Fact]
    public void ReminderEditVm_From_WithPartialWindow_SetsUseWindowFalse()
    {
        var reminder = new Reminder
        {
            Title = "Test",
            WindowStart = new TimeSpan(9, 0, 0),
            WindowEnd = null
        };

        var vm = ReminderEditVm.From(reminder);
        Assert.False(vm.UseWindow);
    }

    [Fact]
    public void TodayVm_Build_FiltersAndSortsUpcomingAndCompleted()
    {
        var now = new DateTime(2026, 6, 1, 12, 0, 0);
        var all = new List<Reminder>
        {
            new() { Id = 1, Title = "Place task", TriggerType = TriggerType.Place, Status = ReminderStatus.Armed },
            new() { Id = 2, Title = "Late time", TriggerType = TriggerType.Time, Time = new TimeSpan(16, 0, 0), Status = ReminderStatus.Armed },
            new() { Id = 3, Title = "Early time", TriggerType = TriggerType.Time, Time = new TimeSpan(8, 0, 0), Status = ReminderStatus.Paused },
            new() { Id = 4, Title = "Other day", TriggerType = TriggerType.Time, DueDate = now.Date.AddDays(1), Status = ReminderStatus.Armed },
            new() { Id = 5, Title = "Done earlier", Status = ReminderStatus.Done, CompletedAt = now.Date.AddHours(7) },
            new() { Id = 6, Title = "Done later", Status = ReminderStatus.Done, CompletedAt = now.Date.AddHours(11) },
            new() { Id = 7, Title = "Done yesterday", Status = ReminderStatus.Done, CompletedAt = now.Date.AddDays(-1) }
        };

        var vm = TodayVm.Build(all, now, "upcoming");

        Assert.Equal("upcoming", vm.Tab);
        Assert.Equal(new[] { 3, 2, 1 }, vm.Upcoming.Select(r => r.Id).ToArray());
        Assert.Equal(new[] { 6, 5 }, vm.Completed.Select(r => r.Id).ToArray());
    }
}
