using System.ComponentModel.DataAnnotations;

namespace MemoPulse.Models;

public class Place
{
    public int Id { get; set; }

    [Required, StringLength(120)]
    public string Name { get; set; } = "";

    [StringLength(250)]
    public string Address { get; set; } = "";

    public double Lat { get; set; }
    public double Lng { get; set; }

    
    [Range(50, 5000)]
    public int RadiusM { get; set; } = 150;

    
    [StringLength(30)]
    public string Category { get; set; } = "Other";

    public List<Reminder> Reminders { get; set; } = new();
}
