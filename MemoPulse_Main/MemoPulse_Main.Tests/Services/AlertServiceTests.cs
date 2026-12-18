using MemoPulse.Models;
using MemoPulse.Services;
using MemoPulse_Main.Tests.TestHelpers;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse_Main.Tests.Services;

public class AlertServiceTests
{
    [Fact]
    public async Task PollAsync_WakesExpiredSnoozedAlerts_AndIgnoresFutureSnoozes()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var svc = new AlertService(db);

        var now = new DateTime(2026, 6, 1, 10, 0, 0);
        var r1 = new Reminder { Title = "Due snooze", TriggerType = TriggerType.Time, Time = new TimeSpan(8, 0, 0) };
        var r2 = new Reminder { Title = "Future snooze", TriggerType = TriggerType.Time, Time = new TimeSpan(8, 0, 0) };
        db.Reminders.AddRange(r1, r2);
        await db.SaveChangesAsync();

        var dueSnooze = new FiredAlert
        {
            ReminderId = r1.Id,
            Reason = AlertReason.Time,
            State = AlertState.Snoozed,
            FiredAt = now.AddHours(-1),
            SnoozedUntil = now
        };
        var futureSnooze = new FiredAlert
        {
            ReminderId = r2.Id,
            Reason = AlertReason.Time,
            State = AlertState.Snoozed,
            FiredAt = now.AddHours(-1),
            SnoozedUntil = now.AddMinutes(5)
        };
        db.FiredAlerts.AddRange(dueSnooze, futureSnooze);
        await db.SaveChangesAsync();

        var toasts = await svc.PollAsync(now);

        Assert.Single(toasts);
        Assert.Equal(AlertState.New, dueSnooze.State);
        Assert.Null(dueSnooze.SnoozedUntil);
        Assert.Equal(now, dueSnooze.FiredAt);
        Assert.Equal(AlertState.Snoozed, futureSnooze.State);
    }

    [Fact]
    public async Task PollAsync_FiresDueTimeRemindersWithinFiveMinutes_AndSkipsDuplicatesOrCompletedOrOutOfWindow()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var svc = new AlertService(db);

        var now = new DateTime(2026, 6, 1, 10, 3, 0);
        var dueReminder = new Reminder { Title = "Take meds", TriggerType = TriggerType.Time, Time = new TimeSpan(10, 0, 0), Status = ReminderStatus.Armed };
        var tooLate = new Reminder { Title = "Missed window", TriggerType = TriggerType.Time, Time = new TimeSpan(9, 57, 59), Status = ReminderStatus.Armed };
        var future = new Reminder { Title = "Not yet", TriggerType = TriggerType.Time, Time = new TimeSpan(10, 4, 0), Status = ReminderStatus.Armed };
        var paused = new Reminder { Title = "Paused", TriggerType = TriggerType.Time, Time = new TimeSpan(10, 0, 0), Status = ReminderStatus.Paused };
        var completedToday = new Reminder { Title = "Done today", TriggerType = TriggerType.Time, Time = new TimeSpan(10, 0, 0), Status = ReminderStatus.Armed, CompletedAt = now.Date.AddHours(8) };
        var dismissedPrior = new Reminder { Title = "Re-fire after dismiss", TriggerType = TriggerType.Time, Time = new TimeSpan(10, 0, 0), Status = ReminderStatus.Armed };
        var alreadyFiredToday = new Reminder { Title = "Already fired", TriggerType = TriggerType.Time, Time = new TimeSpan(10, 0, 0), Status = ReminderStatus.Armed };

        db.Reminders.AddRange(dueReminder, tooLate, future, paused, completedToday, dismissedPrior, alreadyFiredToday);
        await db.SaveChangesAsync();

        db.FiredAlerts.Add(new FiredAlert { ReminderId = dismissedPrior.Id, Reason = AlertReason.Time, FiredAt = now.AddMinutes(-1), State = AlertState.Dismissed });
        db.FiredAlerts.Add(new FiredAlert { ReminderId = alreadyFiredToday.Id, Reason = AlertReason.Time, FiredAt = now.AddMinutes(-1), State = AlertState.New });
        await db.SaveChangesAsync();

        var toasts = await svc.PollAsync(now);

        Assert.Equal(2, toasts.Count);
        var firedIds = await db.FiredAlerts.Where(a => a.State == AlertState.New).Select(a => a.ReminderId).ToListAsync();
        Assert.Contains(dueReminder.Id, firedIds);
        Assert.Contains(dismissedPrior.Id, firedIds);
        Assert.DoesNotContain(tooLate.Id, firedIds);
        Assert.DoesNotContain(future.Id, firedIds);
        Assert.DoesNotContain(paused.Id, firedIds);
        Assert.DoesNotContain(completedToday.Id, firedIds);
    }

    [Fact]
    public async Task HandleGeofenceAsync_ReturnsEmptyForInvalidEventOrMissingPlace()
    {
        using var scope = new TestDbScope();
        var svc = new AlertService(scope.Context);
        var now = new DateTime(2026, 6, 1, 12, 0, 0);

        Assert.Empty(await svc.HandleGeofenceAsync(1, "", now));
        Assert.Empty(await svc.HandleGeofenceAsync(1, "hover", now));
        Assert.Empty(await svc.HandleGeofenceAsync(999, "arrive", now));
    }

    [Fact]
    public async Task HandleGeofenceAsync_TracksVisitLogsAndFiresMatchingLocationReminders()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var svc = new AlertService(db);

        var place = new Place { Name = "Grocery", Lat = 14.5, Lng = 121.0 };
        db.Places.Add(place);
        await db.SaveChangesAsync();

        var arriveInWindow = new Reminder
        {
            Title = "Buy milk",
            TriggerType = TriggerType.Place,
            PlaceId = place.Id,
            Direction = Direction.Arrive,
            WindowStart = new TimeSpan(9, 0, 0),
            WindowEnd = new TimeSpan(18, 0, 0)
        };
        var arriveOutWindow = new Reminder
        {
            Title = "Night check",
            TriggerType = TriggerType.Place,
            PlaceId = place.Id,
            Direction = Direction.Arrive,
            WindowStart = new TimeSpan(20, 0, 0),
            WindowEnd = new TimeSpan(23, 0, 0)
        };
        var leaveOvernightWindow = new Reminder
        {
            Title = "Receipt check",
            TriggerType = TriggerType.Place,
            PlaceId = place.Id,
            Direction = Direction.Leave,
            WindowStart = new TimeSpan(22, 0, 0),
            WindowEnd = new TimeSpan(6, 0, 0)
        };
        db.Reminders.AddRange(arriveInWindow, arriveOutWindow, leaveOvernightWindow);
        await db.SaveChangesAsync();

        var enterTime = new DateTime(2026, 6, 1, 14, 0, 0);
        var enterToasts = await svc.HandleGeofenceAsync(place.Id, "ENTER", enterTime);

        Assert.Single(enterToasts);
        var visit = await db.VisitLogs.SingleAsync();
        Assert.Equal(enterTime, visit.EnteredAt);
        Assert.Null(visit.LeftAt);

        await svc.HandleGeofenceAsync(place.Id, "arrive", enterTime.AddMinutes(5));
        Assert.Equal(1, await db.VisitLogs.CountAsync());

        var exitTime = new DateTime(2026, 6, 1, 23, 30, 0);
        var exitToasts = await svc.HandleGeofenceAsync(place.Id, "exit", exitTime);

        Assert.Single(exitToasts);
        var closedVisit = await db.VisitLogs.SingleAsync();
        Assert.Equal(exitTime, closedVisit.LeftAt);
    }

    [Fact]
    public async Task CompleteReminderAsync_MarksDoneAndSetsCompletedAt()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var svc = new AlertService(db);

        var reminder = new Reminder { Title = "Finish report", Status = ReminderStatus.Armed };
        db.Reminders.Add(reminder);
        await db.SaveChangesAsync();

        var now = new DateTime(2026, 6, 1, 15, 0, 0);
        await svc.CompleteReminderAsync(reminder, now);

        var reloaded = await db.Reminders.FindAsync(reminder.Id);
        Assert.Equal(ReminderStatus.Done, reloaded!.Status);
        Assert.Equal(now, reloaded.CompletedAt);
    }
}
