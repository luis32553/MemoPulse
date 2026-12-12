using System.ComponentModel.DataAnnotations;
using MemoPulse.Helpers;

namespace MemoPulse.Models;

public class Reminder
{
    public int Id { get; set; }

    [Required, StringLength(120)]
    public string Title { get; set; } = "";

    [StringLength(300)]
    public string? Notes { get; set; }

    public TriggerType TriggerType { get; set; } = TriggerType.Time;

    // --- time trigger ---
    public TimeSpan? Time { get; set; }

    /// <summary>Optional one-off date. Ignored when RepeatDays is set.</summary>
    public DateTime? DueDate { get; set; }

    // --- place trigger (a time reminder may also carry a place, just for grouping) ---
    public int? PlaceId { get; set; }
    public Place? Place { get; set; }
    public Direction Direction { get; set; } = Direction.Arrive;

    /// <summary>Only notify when the trigger happens inside this window (place reminders).</summary>
    public TimeSpan? WindowStart { get; set; }
    public TimeSpan? WindowEnd { get; set; }

    /// <summary>Bitmask, Monday = 1 ... Sunday = 64. 0 means "does not repeat".</summary>
    public int RepeatDays { get; set; }

    public Priority Priority { get; set; } = Priority.Normal;
    public ReminderStatus Status { get; set; } = ReminderStatus.Armed;
    public ReminderSource Source { get; set; } = ReminderSource.Manual;

    /// <summary>Key of the Smart pattern that produced this reminder, if any.</summary>
    public string? AutoKey { get; set; }
    public string? AutoReason { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? CompletedAt { get; set; }

    /// <summary>Does this reminder apply on the given calendar day?</summary>
    public bool OccursOn(DateTime day)
    {
        if (RepeatDays != 0) return (RepeatDays & DayMask.Bit(day.DayOfWeek)) != 0;
        if (DueDate.HasValue) return DueDate.Value.Date == day.Date;
        return true; // no repeat and no date: stays on Today until completed
    }

    public bool IsDoneOn(DateTime day) => CompletedAt.HasValue && CompletedAt.Value.Date == day.Date;
}
