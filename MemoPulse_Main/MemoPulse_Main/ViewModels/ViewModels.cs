using System.ComponentModel.DataAnnotations;
using MemoPulse.Models;

namespace MemoPulse.ViewModels;

public class AlertsVm
{
    public DateTime Now { get; set; }
    public List<FiredAlert> New { get; set; } = new();
    public List<Reminder> CompletedToday { get; set; } = new();
    public List<object> JustFired { get; set; } = new();
}

public class SmartVm
{
    public bool AutoCreate { get; set; }
    public List<Reminder> AutoToday { get; set; } = new();
    public List<Suggestion> Suggestions { get; set; } = new();
    public bool GeminiConfigured { get; set; }
    public int ReminderCount { get; set; }
    public string? ErrorMessage { get; set; }
    public string? InfoMessage { get; set; }
}

public class ProfileVm
{
    [Required, StringLength(80)]
    public string Name { get; set; } = "";

    public bool IsEditing { get; set; }
}

public class ChoosePlaceVm
{
    public string From { get; set; } = "places";
    public int? ReminderId { get; set; }
    public Place? Selected { get; set; }
    public string? Error { get; set; }
}

public class PlaceInput
{
    public int PlaceId { get; set; }
    public string Name { get; set; } = "";
    public string? Address { get; set; }
    public double Lat { get; set; }
    public double Lng { get; set; }
    public int RadiusM { get; set; } = 150;
    public string? Category { get; set; }
    public string From { get; set; } = "places";
    public int? ReminderId { get; set; }
}

public record GeoResult(string Name, string Address, double Lat, double Lng, string Category, int? Id = null, int RadiusM = 150);

public class GeofenceEventDto
{
    public int PlaceId { get; set; }
    public string Event { get; set; } = "";
}

public class ReminderEditVm
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string? Notes { get; set; }
    public TriggerType TriggerType { get; set; } = TriggerType.Time;
    public int? PlaceId { get; set; }
    public Place? Place { get; set; }
    public List<Place> Places { get; set; } = new();
    public Direction Direction { get; set; } = Direction.Arrive;
    public TimeSpan? Time { get; set; }
    public DateTime? DueDate { get; set; }
    public bool UseWindow { get; set; }
    public TimeSpan? WindowStart { get; set; }
    public TimeSpan? WindowEnd { get; set; }
    public List<int> Days { get; set; } = new();
    public Priority Priority { get; set; } = Priority.Normal;

    public static ReminderEditVm From(Reminder r) => new()
    {
        Id = r.Id,
        Title = r.Title,
        Notes = r.Notes,
        TriggerType = r.TriggerType,
        PlaceId = r.PlaceId,
        Place = r.Place,
        Direction = r.Direction,
        Time = r.Time,
        DueDate = r.DueDate,
        UseWindow = r.WindowStart.HasValue && r.WindowEnd.HasValue,
        WindowStart = r.WindowStart,
        WindowEnd = r.WindowEnd,
        Days = Enumerable.Range(0, 7).Where(i => (r.RepeatDays & (1 << i)) != 0).ToList(),
        Priority = r.Priority
    };
}

public class TodayVm
{
    public string? Tab { get; set; }
    public List<Reminder> Upcoming { get; set; } = new();
    public List<Reminder> Completed { get; set; } = new();

    public static TodayVm Build(List<Reminder> all, DateTime now, string? tab)
    {
        var day = now.Date;
        var upcoming = all.Where(r => r.Status != ReminderStatus.Done && r.OccursOn(now))
            .OrderBy(r => r.TriggerType == TriggerType.Place ? 1 : 0)
            .ThenBy(r => r.Time)
            .ToList();
        var completed = all.Where(r => r.CompletedAt.HasValue && r.CompletedAt.Value.Date == day)
            .OrderByDescending(r => r.CompletedAt).ToList();
        return new TodayVm { Tab = tab, Upcoming = upcoming, Completed = completed };
    }
}
