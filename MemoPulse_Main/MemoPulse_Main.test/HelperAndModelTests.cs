using MemoPulse.Helpers;
using MemoPulse.Models;
using MemoPulse.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse_Main.test;

[TestFixture]
public class HelperAndModelTests
{
    [Test]
    public void DayMask_Bit_MapsMondayTo1_AndSundayTo64()
    {
        Assert.That(DayMask.Bit(DayOfWeek.Monday), Is.EqualTo(1));
        Assert.That(DayMask.Bit(DayOfWeek.Tuesday), Is.EqualTo(2));
        Assert.That(DayMask.Bit(DayOfWeek.Wednesday), Is.EqualTo(4));
        Assert.That(DayMask.Bit(DayOfWeek.Thursday), Is.EqualTo(8));
        Assert.That(DayMask.Bit(DayOfWeek.Friday), Is.EqualTo(16));
        Assert.That(DayMask.Bit(DayOfWeek.Saturday), Is.EqualTo(32));
        Assert.That(DayMask.Bit(DayOfWeek.Sunday), Is.EqualTo(64));
    }

    [Test]
    public void DayMask_FromDays_IgnoresOutOfRangeAndBuildsMask()
    {
        var mask = DayMask.FromDays(new[] { -1, 0, 2, 6, 7 });
        Assert.That(mask, Is.EqualTo(1 | 4 | 64));
    }

    [Test]
    public void DayMask_FullLabel_FormatsNoneSomeAndAllDays()
    {
        Assert.That(DayMask.FullLabel(0), Is.EqualTo("Doesn't repeat"));
        Assert.That(DayMask.FullLabel(127), Is.EqualTo("Every day"));
        Assert.That(DayMask.FullLabel(1 | 4), Is.EqualTo("Every Mon, Wed"));
    }

    [Test]
    public void Fmt_FormatsTimesWindowsRelativeAndAgo()
    {
        Assert.That(Fmt.Hm(null), Is.EqualTo(""));
        Assert.That(Fmt.Hm(new TimeSpan(9, 5, 0)), Is.EqualTo("09:05"));

        var now = new DateTime(2026, 12, 12, 14, 0, 0);
        Assert.That(Fmt.Relative(new TimeSpan(14, 15, 0), now), Is.EqualTo("In 15 min"));
        Assert.That(Fmt.Relative(new TimeSpan(13, 0, 0), now), Is.EqualTo("Passed today"));

        Assert.That(Fmt.Ago(now.AddSeconds(-20), now), Is.EqualTo("Just now"));
        Assert.That(Fmt.Ago(now.AddMinutes(-12), now), Is.EqualTo("12 min ago"));
        Assert.That(Fmt.Ago(now.AddHours(-3), now), Is.EqualTo("3 hr ago"));
        Assert.That(Fmt.Ago(now.AddDays(-2), now), Is.EqualTo("2 day ago"));
        Assert.That(Fmt.Window(new TimeSpan(9, 0, 0), new TimeSpan(17, 0, 0)), Does.Contain(" to "));
    }

    [Test]
    public void Icons_KnownUnknownAndCategoriesWork()
    {
        var known = Icons.Get("bell", 20).ToString();
        var fallback = Icons.Get("nonexistent-icon", 20).ToString();
        var pin = Icons.Get("pin", 20).ToString();

        Assert.That(known, Does.Contain("width=\"20\""));
        Assert.That(fallback, Is.EqualTo(pin));

        Assert.That(Icons.CategoryIcon("Grocery"), Is.EqualTo("bag"));
        Assert.That(Icons.CategoryIcon("Home"), Is.EqualTo("home"));
        Assert.That(Icons.CategoryIcon("Gym"), Is.EqualTo("walk"));
        Assert.That(Icons.CategoryIcon("Work"), Is.EqualTo("calendar"));
        Assert.That(Icons.CategoryIcon("Other"), Is.EqualTo("pin"));
    }

    [Test]
    public void Reminder_OccursOn_And_IsDoneOn_BehaveCorrectly()
    {
        var monday = new DateTime(2026, 12, 14, 10, 0, 0); // Monday
        var tuesday = monday.AddDays(1);

        var repeating = new Reminder { RepeatDays = DayMask.Bit(DayOfWeek.Monday) };
        Assert.That(repeating.OccursOn(monday), Is.True);
        Assert.That(repeating.OccursOn(tuesday), Is.False);

        var oneOff = new Reminder { DueDate = monday.Date };
        Assert.That(oneOff.OccursOn(monday), Is.True);
        Assert.That(oneOff.OccursOn(tuesday), Is.False);

        var undated = new Reminder();
        Assert.That(undated.OccursOn(monday), Is.True);
        Assert.That(undated.OccursOn(tuesday), Is.True);

        undated.CompletedAt = monday;
        Assert.That(undated.IsDoneOn(monday), Is.True);
        Assert.That(undated.IsDoneOn(tuesday), Is.False);
    }

    [Test]
    public void TodayVm_Build_SplitsUpcomingAndCompletedSorted()
    {
        var now = new DateTime(2026, 12, 14, 9, 0, 0);
        var list = new List<Reminder>
        {
            new() { Id = 1, Title = "Place", TriggerType = TriggerType.Place, Status = ReminderStatus.Armed },
            new() { Id = 2, Title = "Later", TriggerType = TriggerType.Time, Time = new TimeSpan(15, 0, 0), Status = ReminderStatus.Armed },
            new() { Id = 3, Title = "Sooner", TriggerType = TriggerType.Time, Time = new TimeSpan(10, 0, 0), Status = ReminderStatus.Armed },
            new() { Id = 4, Title = "DoneToday", Status = ReminderStatus.Done, CompletedAt = now.AddHours(-1) },
            new() { Id = 5, Title = "DoneYesterday", Status = ReminderStatus.Done, CompletedAt = now.AddDays(-1) }
        };

        var vm = TodayVm.Build(list, now, "all");

        Assert.That(vm.Tab, Is.EqualTo("all"));
        Assert.That(vm.Upcoming.Select(r => r.Id), Is.EqualTo(new[] { 3, 2, 1 }));
        Assert.That(vm.Completed.Select(r => r.Id), Is.EqualTo(new[] { 4 }));
    }

    [Test]
    public async Task AppDbContext_DeletePlaceSetsReminderPlaceIdNull_AndCascadesVisitLogsAndAlerts()
    {
        var (db, conn) = TestDbFactory.CreateSqliteDb();
        await using var _ = db;
        using var __ = conn;

        var place = new Place { Name = "Market", Lat = 14.5, Lng = 121.0, RadiusM = 150, Category = "Grocery" };
        db.Places.Add(place);
        await db.SaveChangesAsync();

        var reminder = new Reminder { Title = "Buy milk", TriggerType = TriggerType.Place, PlaceId = place.Id };
        db.Reminders.Add(reminder);
        db.VisitLogs.Add(new VisitLog { PlaceId = place.Id, EnteredAt = DateTime.Now });
        await db.SaveChangesAsync();

        db.FiredAlerts.Add(new FiredAlert { ReminderId = reminder.Id, Reason = AlertReason.Location });
        await db.SaveChangesAsync();

        db.Places.Remove(place);
        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();
        var savedReminder = await db.Reminders.FindAsync(reminder.Id);
        Assert.That(savedReminder, Is.Not.Null);
        Assert.That(savedReminder!.PlaceId, Is.Null);
        Assert.That(await db.VisitLogs.CountAsync(), Is.EqualTo(0));

        db.Reminders.Remove(savedReminder);
        await db.SaveChangesAsync();
        Assert.That(await db.FiredAlerts.CountAsync(), Is.EqualTo(0));
    }
}
