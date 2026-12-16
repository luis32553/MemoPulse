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

    
    public TimeSpan? Time { get; set; }

    
    public DateTime? DueDate { get; set; }

    
    public int? PlaceId { get; set; }
    public Place? Place { get; set; }
    public Direction Direction { get; set; } = Direction.Arrive;

    
    public TimeSpan? WindowStart { get; set; }
    public TimeSpan? WindowEnd { get; set; }

    
    public int RepeatDays { get; set; }

    public Priority Priority { get; set; } = Priority.Normal;
    public ReminderStatus Status { get; set; } = ReminderStatus.Armed;
    public ReminderSource Source { get; set; } = ReminderSource.Manual;

    
    public string? AutoKey { get; set; }
    public string? AutoReason { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? CompletedAt { get; set; }

    
    public bool OccursOn(DateTime day)
    {
        if (RepeatDays != 0) return (RepeatDays & DayMask.Bit(day.DayOfWeek)) != 0;
        if (DueDate.HasValue) return DueDate.Value.Date == day.Date;
        return true; 
    }

    public bool IsDoneOn(DateTime day) => CompletedAt.HasValue && CompletedAt.Value.Date == day.Date;
}
