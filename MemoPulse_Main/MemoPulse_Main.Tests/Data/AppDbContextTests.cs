using MemoPulse.Models;
using MemoPulse_Main.Tests.TestHelpers;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse_Main.Tests.Data;

public class AppDbContextTests
{
    [Fact]
    public void DbSets_AreInitializedAndPersistAllEntities()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;

        var place = new Place { Name = "Office", Lat = 14.5, Lng = 121.0 };
        var reminder = new Reminder { Title = "Badge in", TriggerType = TriggerType.Place, Place = place };
        var visit = new VisitLog { Place = place, EnteredAt = new DateTime(2026, 1, 1, 9, 0, 0) };
        var alert = new FiredAlert { Reminder = reminder, Reason = AlertReason.Location };
        var suggestion = new Suggestion { Key = "k1", Title = "Take break" };
        var setting = new AppSetting { AutoCreate = false };
        var profile = new UserProfile { Name = "Casey" };

        db.Places.Add(place);
        db.Reminders.Add(reminder);
        db.VisitLogs.Add(visit);
        db.FiredAlerts.Add(alert);
        db.Suggestions.Add(suggestion);
        db.AppSettings.Add(setting);
        db.UserProfiles.Add(profile);
        db.SaveChanges();

        Assert.Equal(1, db.Places.Count());
        Assert.Equal(1, db.Reminders.Count());
        Assert.Equal(1, db.VisitLogs.Count());
        Assert.Equal(1, db.FiredAlerts.Count());
        Assert.Equal(1, db.Suggestions.Count());
        Assert.Equal(1, db.AppSettings.Count());
        Assert.Equal(1, db.UserProfiles.Count());
    }

    [Fact]
    public async Task DeletingPlace_SetsReminderPlaceIdToNull_AndCascadesVisitLogs()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;

        var place = new Place { Name = "Gym", Lat = 14.6, Lng = 121.0 };
        db.Places.Add(place);
        await db.SaveChangesAsync();

        var reminder = new Reminder { Title = "Workout", TriggerType = TriggerType.Place, PlaceId = place.Id };
        var visit = new VisitLog { PlaceId = place.Id, EnteredAt = DateTime.UtcNow };
        db.Reminders.Add(reminder);
        db.VisitLogs.Add(visit);
        await db.SaveChangesAsync();

        db.Places.Remove(place);
        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();
        var reloadedReminder = await db.Reminders.FindAsync(reminder.Id);
        Assert.NotNull(reloadedReminder);
        Assert.Null(reloadedReminder!.PlaceId);
        Assert.Empty(await db.VisitLogs.ToListAsync());
    }

    [Fact]
    public async Task DeletingReminder_CascadesFiredAlerts()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;

        var reminder = new Reminder { Title = "Hydrate" };
        db.Reminders.Add(reminder);
        await db.SaveChangesAsync();

        db.FiredAlerts.Add(new FiredAlert { ReminderId = reminder.Id, Reason = AlertReason.Time });
        await db.SaveChangesAsync();

        db.Reminders.Remove(reminder);
        await db.SaveChangesAsync();

        Assert.Empty(await db.FiredAlerts.ToListAsync());
    }
}
