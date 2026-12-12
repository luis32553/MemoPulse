using MemoPulse.Data;
using MemoPulse.Models;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse.Services;

public class AlertService
{
    private readonly AppDbContext _db;

    public AlertService(AppDbContext db) => _db = db;

    public async Task<List<object>> PollAsync(DateTime now)
    {
        var result = new List<object>();

        var snoozes = await _db.FiredAlerts
            .Include(a => a.Reminder)
            .Where(a => a.State == AlertState.Snoozed &&
                        a.SnoozedUntil != null &&
                        a.SnoozedUntil <= now)
            .ToListAsync();

        foreach (var alert in snoozes)
        {
            alert.State = AlertState.New;
            alert.SnoozedUntil = null;
            alert.FiredAt = now;
            result.Add(await BuildToastAsync(alert));
        }

        var due = await _db.Reminders
            .Include(r => r.Place)
            .Where(r => r.Status == ReminderStatus.Armed &&
                        r.TriggerType == TriggerType.Time &&
                        r.Time != null)
            .ToListAsync();

        foreach (var reminder in due)
        {
            if (!reminder.OccursOn(now) || reminder.CompletedAt?.Date == now.Date)
                continue;

            var target = now.Date.Add(reminder.Time!.Value);
            if (now < target || now - target > TimeSpan.FromMinutes(5))
                continue;

            var alreadyFired = await _db.FiredAlerts.AnyAsync(a =>
                a.ReminderId == reminder.Id &&
                a.Reason == AlertReason.Time &&
                a.FiredAt.Date == now.Date &&
                a.State != AlertState.Dismissed);
            if (alreadyFired) continue;

            var alert = new FiredAlert
            {
                Reminder = reminder,
                FiredAt = now,
                Reason = AlertReason.Time,
                State = AlertState.New
            };
            _db.FiredAlerts.Add(alert);
            await _db.SaveChangesAsync();
            result.Add(await BuildToastAsync(alert));
        }

        await _db.SaveChangesAsync();
        return result;
    }

    public async Task<List<object>> HandleGeofenceAsync(int placeId, string eventName, DateTime now)
    {
        var result = new List<object>();
        if (string.IsNullOrWhiteSpace(eventName)) return result;

        Direction direction;
        if (eventName.Equals("leave", StringComparison.OrdinalIgnoreCase) ||
            eventName.Equals("exit", StringComparison.OrdinalIgnoreCase))
        {
            direction = Direction.Leave;
        }
        else if (eventName.Equals("arrive", StringComparison.OrdinalIgnoreCase) ||
                 eventName.Equals("enter", StringComparison.OrdinalIgnoreCase))
        {
            direction = Direction.Arrive;
        }
        else
        {
            return result;
        }

        var place = await _db.Places.FindAsync(placeId);
        if (place is null) return result;

        if (direction == Direction.Arrive)
        {
            var openVisit = await _db.VisitLogs
                .Where(v => v.PlaceId == placeId && v.LeftAt == null)
                .OrderByDescending(v => v.EnteredAt)
                .FirstOrDefaultAsync();
            if (openVisit is null)
                _db.VisitLogs.Add(new VisitLog { PlaceId = placeId, EnteredAt = now });
        }
        else
        {
            var openVisit = await _db.VisitLogs
                .Where(v => v.PlaceId == placeId && v.LeftAt == null)
                .OrderByDescending(v => v.EnteredAt)
                .FirstOrDefaultAsync();
            if (openVisit is not null) openVisit.LeftAt = now;
        }

        var reminders = await _db.Reminders
            .Where(r => r.Status == ReminderStatus.Armed &&
                        r.TriggerType == TriggerType.Place &&
                        r.PlaceId == placeId &&
                        r.Direction == direction)
            .ToListAsync();

        foreach (var reminder in reminders)
        {
            if (!reminder.OccursOn(now))
                continue;
            if (reminder.WindowStart.HasValue && reminder.WindowEnd.HasValue)
            {
                var time = now.TimeOfDay;
                var inWindow = reminder.WindowStart <= reminder.WindowEnd
                    ? time >= reminder.WindowStart && time <= reminder.WindowEnd
                    : time >= reminder.WindowStart || time <= reminder.WindowEnd;
                if (!inWindow) continue;
            }

            var alert = new FiredAlert
            {
                Reminder = reminder,
                FiredAt = now,
                Reason = AlertReason.Location,
                State = AlertState.New
            };
            _db.FiredAlerts.Add(alert);
            await _db.SaveChangesAsync();
            result.Add(await BuildToastAsync(alert));
        }

        await _db.SaveChangesAsync();
        return result;
    }

    public async Task CompleteReminderAsync(Reminder reminder, DateTime now)
    {
        reminder.Status = ReminderStatus.Done;
        reminder.CompletedAt = now;
        await _db.SaveChangesAsync();
    }

    private Task<object> BuildToastAsync(FiredAlert alert) =>
        Task.FromResult<object>(new
        {
            alertId = alert.Id,
            title = alert.Reminder.Title,
            body = alert.Reason == AlertReason.Location
                ? "Location reminder"
                : "Time reached"
        });
}
