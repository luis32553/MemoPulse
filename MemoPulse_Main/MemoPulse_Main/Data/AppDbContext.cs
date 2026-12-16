using MemoPulse.Models;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Reminder> Reminders => Set<Reminder>();
    public DbSet<Place> Places => Set<Place>();
    public DbSet<VisitLog> VisitLogs => Set<VisitLog>();
    public DbSet<FiredAlert> FiredAlerts => Set<FiredAlert>();
    public DbSet<Suggestion> Suggestions => Set<Suggestion>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Reminder>()
            .HasOne(r => r.Place)
            .WithMany(p => p.Reminders)
            .HasForeignKey(r => r.PlaceId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<FiredAlert>()
            .HasOne(a => a.Reminder)
            .WithMany()
            .HasForeignKey(a => a.ReminderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<VisitLog>()
            .HasOne(v => v.Place)
            .WithMany()
            .HasForeignKey(v => v.PlaceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
