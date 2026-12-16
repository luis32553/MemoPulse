using System.ComponentModel.DataAnnotations;

namespace MemoPulse.Models;


public class VisitLog
{
    public int Id { get; set; }
    public int PlaceId { get; set; }
    public Place Place { get; set; } = null!;
    public DateTime EnteredAt { get; set; }
    public DateTime? LeftAt { get; set; }
}


public class FiredAlert
{
    public int Id { get; set; }
    public int ReminderId { get; set; }
    public Reminder Reminder { get; set; } = null!;
    public DateTime FiredAt { get; set; } = DateTime.Now;
    public AlertReason Reason { get; set; }
    public AlertState State { get; set; } = AlertState.New;
    public DateTime? SnoozedUntil { get; set; }
}


public class Suggestion
{
    public int Id { get; set; }

    [Required, StringLength(80)]
    public string Key { get; set; } = "";

    [Required, StringLength(120)]
    public string Title { get; set; } = "";

    public string? Notes { get; set; }
    public string TriggerSummary { get; set; } = "";
    public string Reason { get; set; } = "";
    public string PatternType { get; set; } = "Routine pattern";

    public TriggerType TriggerType { get; set; } = TriggerType.Time;
    public Direction Direction { get; set; } = Direction.Arrive;
    public int? PlaceId { get; set; }
    public TimeSpan? Time { get; set; }
    public int RepeatDays { get; set; }
    public Priority Priority { get; set; } = Priority.Normal;

    
    public bool AutoCreatable { get; set; }

    public bool Dismissed { get; set; }
    public bool Accepted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class AppSetting
{
    public int Id { get; set; }
    public bool AutoCreate { get; set; } = true;
}

public class UserProfile
{
    public int Id { get; set; }

    [Required, StringLength(80)]
    public string Name { get; set; } = "";
}
