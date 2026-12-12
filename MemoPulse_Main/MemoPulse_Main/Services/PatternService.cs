using MemoPulse.Data;
using MemoPulse.Models;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse.Services;

public class PatternService
{
    private readonly AppDbContext _db;

    public PatternService(AppDbContext db) => _db = db;

    public async Task<bool> GetAutoCreateAsync() =>
        (await _db.AppSettings.Select(s => (bool?)s.AutoCreate).FirstOrDefaultAsync()) ?? true;

    public async Task SetAutoCreateAsync(bool enabled)
    {
        var setting = await _db.AppSettings.FirstOrDefaultAsync();
        if (setting is null)
        {
            setting = new AppSetting { AutoCreate = enabled };
            _db.AppSettings.Add(setting);
        }
        else setting.AutoCreate = enabled;
        await _db.SaveChangesAsync();
    }

    public async Task RefreshAsync()
    {
        var places = await _db.VisitLogs
            .Include(v => v.Place)
            .Where(v => v.LeftAt != null)
            .GroupBy(v => v.PlaceId)
            .Where(g => g.Count() >= 3)
            .Select(g => g.Key)
            .ToListAsync();

        foreach (var placeId in places)
        {
            var key = $"place-{placeId}";
            if (await _db.Suggestions.AnyAsync(s => s.Key == key && !s.Dismissed && !s.Accepted))
                continue;
            var place = await _db.Places.FindAsync(placeId);
            if (place is null) continue;
            _db.Suggestions.Add(new Suggestion
            {
                Key = key,
                Title = $"Stop by {place.Name}",
                TriggerSummary = $"When you arrive at {place.Name}",
                Reason = $"You visit {place.Name} regularly.",
                PatternType = "Activity pattern",
                TriggerType = TriggerType.Place,
                Direction = Direction.Arrive,
                PlaceId = placeId,
                Priority = Priority.Normal
            });
        }
        await _db.SaveChangesAsync();
    }

    public async Task AcceptAsync(int id)
    {
        var suggestion = await _db.Suggestions.FindAsync(id);
        if (suggestion is null) return;
        suggestion.Accepted = true;
        _db.Reminders.Add(new Reminder
        {
            Title = suggestion.Title,
            Notes = suggestion.Reason,
            TriggerType = suggestion.TriggerType,
            PlaceId = suggestion.PlaceId,
            Direction = suggestion.Direction,
            Time = suggestion.Time,
            RepeatDays = suggestion.RepeatDays,
            Priority = suggestion.Priority,
            Status = ReminderStatus.Armed,
            Source = ReminderSource.Auto,
            AutoKey = suggestion.Key,
            AutoReason = suggestion.Reason
        });
        await _db.SaveChangesAsync();
    }

    public async Task DismissAsync(int id)
    {
        var suggestion = await _db.Suggestions.FindAsync(id);
        if (suggestion is null) return;
        suggestion.Dismissed = true;
        await _db.SaveChangesAsync();
    }

    public async Task UndoAutoAsync(int id)
    {
        var reminder = await _db.Reminders.FindAsync(id);
        if (reminder is null || reminder.Source != ReminderSource.Auto) return;
        _db.Reminders.Remove(reminder);
        await _db.SaveChangesAsync();
    }
}
