using MemoPulse.Models;
using MemoPulse.Services;
using MemoPulse_Main.Tests.TestHelpers;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse_Main.Tests.Services;

public class PatternServiceTests
{
    [Fact]
    public async Task AutoCreate_DefaultsToTrueAndCanBeUpdated()
    {
        using var scope = new TestDbScope();
        var svc = new PatternService(scope.Context);

        Assert.True(await svc.GetAutoCreateAsync());

        await svc.SetAutoCreateAsync(false);
        Assert.False(await svc.GetAutoCreateAsync());

        await svc.SetAutoCreateAsync(true);
        Assert.True(await svc.GetAutoCreateAsync());
        Assert.Equal(1, await scope.Context.AppSettings.CountAsync());
    }

    [Fact]
    public async Task RefreshAsync_CreatesSuggestionOnlyForPlacesWithAtLeastThreeCompletedVisits_AndAvoidsDuplicates()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var svc = new PatternService(db);

        var frequent = new Place { Name = "Cafe", Lat = 14.5, Lng = 121.0 };
        var infrequent = new Place { Name = "Bank", Lat = 14.6, Lng = 121.1 };
        db.Places.AddRange(frequent, infrequent);
        await db.SaveChangesAsync();

        var t = new DateTime(2026, 6, 1, 9, 0, 0);
        db.VisitLogs.AddRange(
            new VisitLog { PlaceId = frequent.Id, EnteredAt = t, LeftAt = t.AddMinutes(30) },
            new VisitLog { PlaceId = frequent.Id, EnteredAt = t.AddDays(1), LeftAt = t.AddDays(1).AddMinutes(20) },
            new VisitLog { PlaceId = frequent.Id, EnteredAt = t.AddDays(2), LeftAt = t.AddDays(2).AddMinutes(40) },
            new VisitLog { PlaceId = infrequent.Id, EnteredAt = t, LeftAt = t.AddMinutes(10) },
            new VisitLog { PlaceId = infrequent.Id, EnteredAt = t.AddDays(1), LeftAt = t.AddDays(1).AddMinutes(10) },
            new VisitLog { PlaceId = infrequent.Id, EnteredAt = t.AddDays(2), LeftAt = null }
        );
        await db.SaveChangesAsync();

        await svc.RefreshAsync();

        var suggestion = await db.Suggestions.SingleAsync();
        Assert.Equal($"place-{frequent.Id}", suggestion.Key);
        Assert.Equal("Stop by Cafe", suggestion.Title);
        Assert.Equal(TriggerType.Place, suggestion.TriggerType);

        await svc.RefreshAsync();
        Assert.Equal(1, await db.Suggestions.CountAsync());
    }

    [Fact]
    public async Task AcceptAsync_MarksSuggestionAcceptedAndCreatesAutoReminder()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var svc = new PatternService(db);

        var suggestion = new Suggestion
        {
            Key = "gemini-1",
            Title = "Stretch",
            Reason = "Daily desk habit",
            TriggerType = TriggerType.Time,
            Time = new TimeSpan(15, 0, 0),
            RepeatDays = 31,
            Priority = Priority.High
        };
        db.Suggestions.Add(suggestion);
        await db.SaveChangesAsync();

        await svc.AcceptAsync(suggestion.Id);

        Assert.True(suggestion.Accepted);
        var reminder = await db.Reminders.SingleAsync();
        Assert.Equal("Stretch", reminder.Title);
        Assert.Equal(ReminderSource.Auto, reminder.Source);
        Assert.Equal("gemini-1", reminder.AutoKey);
        Assert.Equal(ReminderStatus.Armed, reminder.Status);

        await svc.AcceptAsync(9999);
    }

    [Fact]
    public async Task DismissAsync_AndUndoAutoAsync_HandleValidAndInvalidTargets()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var svc = new PatternService(db);

        var suggestion = new Suggestion { Key = "k1", Title = "Idea" };
        var autoReminder = new Reminder { Title = "Auto", Source = ReminderSource.Auto };
        var manualReminder = new Reminder { Title = "Manual", Source = ReminderSource.Manual };
        db.Suggestions.Add(suggestion);
        db.Reminders.AddRange(autoReminder, manualReminder);
        await db.SaveChangesAsync();

        await svc.DismissAsync(suggestion.Id);
        await svc.DismissAsync(9999);
        Assert.True(suggestion.Dismissed);

        await svc.UndoAutoAsync(manualReminder.Id);
        await svc.UndoAutoAsync(9999);
        await svc.UndoAutoAsync(autoReminder.Id);

        var remaining = await db.Reminders.ToListAsync();
        Assert.Single(remaining);
        Assert.Equal(manualReminder.Id, remaining[0].Id);
    }
}
