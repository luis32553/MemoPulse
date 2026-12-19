using MemoPulse.Models;
using MemoPulse.Services;
using MemoPulse.ViewModels;
using MemoPulse_Main.Tests.TestHelpers;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MemoPulse_Main.Tests.Services;

public class ReminderServiceTests
{
    [Fact]
    public void Validate_ChecksTitlePlaceTimeAndWindowRequirements()
    {
        using var scope = new TestDbScope();
        var svc = new ReminderService(scope.Context);

        var badTime = new ReminderEditVm { Title = " ", TriggerType = TriggerType.Time, Time = null };
        var ms1 = new ModelStateDictionary();
        svc.Validate(badTime, ms1);
        Assert.False(ms1.IsValid);
        Assert.True(ms1.ContainsKey(nameof(ReminderEditVm.Title)));
        Assert.True(ms1.ContainsKey(nameof(ReminderEditVm.Time)));

        var badPlace = new ReminderEditVm
        {
            Title = "Arrive",
            TriggerType = TriggerType.Place,
            PlaceId = null,
            UseWindow = true,
            WindowStart = new TimeSpan(9, 0, 0),
            WindowEnd = null
        };
        var ms2 = new ModelStateDictionary();
        svc.Validate(badPlace, ms2);
        Assert.False(ms2.IsValid);
        Assert.True(ms2.ContainsKey(nameof(ReminderEditVm.PlaceId)));
        Assert.True(ms2.ContainsKey(nameof(ReminderEditVm.WindowStart)));

        var valid = new ReminderEditVm
        {
            Title = "Shop",
            TriggerType = TriggerType.Place,
            PlaceId = 1,
            UseWindow = true,
            WindowStart = new TimeSpan(9, 0, 0),
            WindowEnd = new TimeSpan(17, 0, 0)
        };
        var ms3 = new ModelStateDictionary();
        svc.Validate(valid, ms3);
        Assert.True(ms3.IsValid);
    }

    [Fact]
    public async Task SaveAsync_CreatesTimeAndPlaceRemindersAndNormalizesFields()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var svc = new ReminderService(db);

        var place = new Place { Name = "Office", Lat = 14.5, Lng = 121.0 };
        db.Places.Add(place);
        await db.SaveChangesAsync();

        var timeVm = new ReminderEditVm
        {
            Title = "  Morning Standup ",
            Notes = "   ",
            TriggerType = TriggerType.Time,
            PlaceId = place.Id,
            Time = new TimeSpan(9, 30, 0),
            DueDate = new DateTime(2026, 6, 1, 18, 0, 0),
            UseWindow = true,
            WindowStart = new TimeSpan(8, 0, 0),
            WindowEnd = new TimeSpan(10, 0, 0),
            Days = new List<int> { 0, 2 }
        };

        var created = await svc.SaveAsync(timeVm);
        Assert.NotNull(created);
        Assert.Equal("Morning Standup", created!.Title);
        Assert.Null(created.Notes);
        Assert.Null(created.PlaceId);
        Assert.Null(created.WindowStart);
        Assert.Null(created.WindowEnd);
        Assert.Equal(new DateTime(2026, 6, 1), created.DueDate);
        Assert.Equal(5, created.RepeatDays);
    }

    [Fact]
    public async Task SaveAsync_UpdatesDoneReminderRearmsIt_AndReturnsNullForMissingId()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var svc = new ReminderService(db);

        var place = new Place { Name = "Home", Lat = 14.5, Lng = 121.0 };
        db.Places.Add(place);
        await db.SaveChangesAsync();

        var existing = new Reminder
        {
            Title = "Old",
            Status = ReminderStatus.Done,
            CompletedAt = DateTime.UtcNow
        };
        db.Reminders.Add(existing);
        await db.SaveChangesAsync();

        var missing = await svc.SaveAsync(new ReminderEditVm { Id = 9999, Title = "Missing" });
        Assert.Null(missing);

        var updated = await svc.SaveAsync(new ReminderEditVm
        {
            Id = existing.Id,
            Title = "Updated",
            Notes = "  keep  ",
            TriggerType = TriggerType.Place,
            PlaceId = place.Id,
            Direction = Direction.Leave,
            UseWindow = true,
            WindowStart = new TimeSpan(17, 0, 0),
            WindowEnd = new TimeSpan(19, 0, 0)
        });

        Assert.NotNull(updated);
        Assert.Equal(ReminderStatus.Armed, updated!.Status);
        Assert.Null(updated.CompletedAt);
        Assert.Equal("keep", updated.Notes);
        Assert.Null(updated.Time);
        Assert.Null(updated.DueDate);
    }

    [Fact]
    public async Task DeleteAsync_AndReopenAsync_HandleExistingAndMissingIds()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var svc = new ReminderService(db);

        var r = new Reminder { Title = "Task", Status = ReminderStatus.Done, CompletedAt = DateTime.UtcNow };
        db.Reminders.Add(r);
        await db.SaveChangesAsync();

        await svc.ReopenAsync(9999);
        await svc.ReopenAsync(r.Id);
        Assert.Equal(ReminderStatus.Armed, r.Status);
        Assert.Null(r.CompletedAt);

        Assert.False(await svc.DeleteAsync(9999));
        Assert.True(await svc.DeleteAsync(r.Id));
        Assert.Empty(db.Reminders.ToList());
    }
}
