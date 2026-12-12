using System.Net;
using System.Text;
using System.Text.Json;
using MemoPulse.Models;
using MemoPulse.Services;
using MemoPulse.ViewModels;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse_Main.test;

[TestFixture]
public class ServiceTests
{
    [Test]
    public void ReminderService_Validate_ChecksTimePlaceAndWindowRules()
    {
        var (db, conn) = TestDbFactory.CreateSqliteDb();
        using var _ = db;
        using var __ = conn;
        var svc = new ReminderService(db);

        var msTime = new ModelStateDictionary();
        svc.Validate(new ReminderEditVm { TriggerType = TriggerType.Time, Title = " " }, msTime);
        Assert.That(msTime.IsValid, Is.False);
        Assert.That(msTime.ContainsKey(nameof(ReminderEditVm.Title)), Is.True);
        Assert.That(msTime.ContainsKey(nameof(ReminderEditVm.Time)), Is.True);

        var msPlace = new ModelStateDictionary();
        svc.Validate(new ReminderEditVm { TriggerType = TriggerType.Place, Title = "Buy", UseWindow = true }, msPlace);
        Assert.That(msPlace.IsValid, Is.False);
        Assert.That(msPlace.ContainsKey(nameof(ReminderEditVm.PlaceId)), Is.True);
        Assert.That(msPlace.ContainsKey(nameof(ReminderEditVm.WindowStart)), Is.True);

        var msValid = new ModelStateDictionary();
        svc.Validate(new ReminderEditVm
        {
            TriggerType = TriggerType.Time,
            Title = "Stretch",
            Time = new TimeSpan(10, 0, 0)
        }, msValid);
        Assert.That(msValid.IsValid, Is.True);
    }

    [Test]
    public async Task ReminderService_SaveDeleteReopen_FullLifecycle()
    {
        var (db, conn) = TestDbFactory.CreateSqliteDb();
        await using var _ = db;
        using var __ = conn;
        var svc = new ReminderService(db);

        var created = await svc.SaveAsync(new ReminderEditVm
        {
            Title = "  Take vitamins ",
            Notes = "  With water ",
            TriggerType = TriggerType.Time,
            Time = new TimeSpan(8, 30, 0),
            Days = new List<int> { 0, 2 },
            Priority = Priority.High
        });

        Assert.That(created, Is.Not.Null);
        Assert.That(created!.Title, Is.EqualTo("Take vitamins"));
        Assert.That(created.Notes, Is.EqualTo("With water"));
        Assert.That(created.RepeatDays, Is.EqualTo(1 | 4));

        created.Status = ReminderStatus.Done;
        created.CompletedAt = DateTime.Now;
        await db.SaveChangesAsync();

        var updated = await svc.SaveAsync(new ReminderEditVm
        {
            Id = created.Id,
            Title = "Take vitamins updated",
            TriggerType = TriggerType.Time,
            Time = new TimeSpan(9, 0, 0)
        });

        Assert.That(updated, Is.Not.Null);
        Assert.That(updated!.Status, Is.EqualTo(ReminderStatus.Armed));
        Assert.That(updated.CompletedAt, Is.Null);

        updated.Status = ReminderStatus.Done;
        updated.CompletedAt = DateTime.Now;
        await db.SaveChangesAsync();

        await svc.ReopenAsync(updated.Id);
        Assert.That(updated.Status, Is.EqualTo(ReminderStatus.Armed));
        Assert.That(updated.CompletedAt, Is.Null);

        Assert.That(await svc.SaveAsync(new ReminderEditVm { Id = 9999, Title = "Missing" }), Is.Null);
        Assert.That(await svc.DeleteAsync(updated.Id), Is.True);
        Assert.That(await svc.DeleteAsync(updated.Id), Is.False);
    }

    [Test]
    public async Task AlertService_PollAsync_FiresDueTimeRemindersOnce_AndWakesSnoozes()
    {
        var (db, conn) = TestDbFactory.CreateSqliteDb();
        await using var _ = db;
        using var __ = conn;
        var svc = new AlertService(db);

        var now = new DateTime(2026, 12, 14, 10, 0, 30); // Monday
        var dueReminder = new Reminder
        {
            Title = "Stand up",
            TriggerType = TriggerType.Time,
            Time = new TimeSpan(10, 0, 0),
            Status = ReminderStatus.Armed
        };
        var futureReminder = new Reminder
        {
            Title = "Lunch",
            TriggerType = TriggerType.Time,
            Time = new TimeSpan(12, 0, 0),
            Status = ReminderStatus.Armed
        };
        db.Reminders.AddRange(dueReminder, futureReminder);
        await db.SaveChangesAsync();

        var firstPoll = await svc.PollAsync(now);
        Assert.That(firstPoll, Has.Count.EqualTo(1));
        var payload = JsonSerializer.SerializeToElement(firstPoll[0]);
        Assert.That(payload.GetProperty("title").GetString(), Is.EqualTo("Stand up"));
        Assert.That(payload.GetProperty("body").GetString(), Is.EqualTo("Time reached"));

        // Second poll within the minute does not duplicate
        var secondPoll = await svc.PollAsync(now.AddSeconds(20));
        Assert.That(secondPoll, Is.Empty);

        // Snooze alert and verify PollAsync wakes it up when SnoozedUntil <= now
        var alert = await db.FiredAlerts.SingleAsync();
        alert.State = AlertState.Snoozed;
        alert.SnoozedUntil = now.AddMinutes(5);
        await db.SaveChangesAsync();

        var wakePoll = await svc.PollAsync(now.AddMinutes(5));
        Assert.That(wakePoll, Has.Count.EqualTo(1));
        Assert.That(alert.State, Is.EqualTo(AlertState.New));
        Assert.That(alert.SnoozedUntil, Is.Null);
    }

    [Test]
    public async Task AlertService_HandleGeofenceAsync_TracksVisitsAndAppliesWindows()
    {
        var (db, conn) = TestDbFactory.CreateSqliteDb();
        await using var _ = db;
        using var __ = conn;
        var svc = new AlertService(db);

        var place = new Place { Name = "Office", Lat = 14.5, Lng = 121.0, RadiusM = 150, Category = "Work" };
        db.Places.Add(place);
        await db.SaveChangesAsync();

        var inWindowArrive = new Reminder
        {
            Title = "Badge in",
            TriggerType = TriggerType.Place,
            PlaceId = place.Id,
            Direction = Direction.Arrive,
            WindowStart = new TimeSpan(8, 0, 0),
            WindowEnd = new TimeSpan(18, 0, 0)
        };
        var overnightLeave = new Reminder
        {
            Title = "Lock up",
            TriggerType = TriggerType.Place,
            PlaceId = place.Id,
            Direction = Direction.Leave,
            WindowStart = new TimeSpan(22, 0, 0),
            WindowEnd = new TimeSpan(5, 0, 0)
        };
        db.Reminders.AddRange(inWindowArrive, overnightLeave);
        await db.SaveChangesAsync();

        var morning = new DateTime(2026, 12, 14, 9, 0, 0);
        var enterAlerts = await svc.HandleGeofenceAsync(place.Id, "enter", morning);
        Assert.That(enterAlerts, Has.Count.EqualTo(1));
        var openVisit = await db.VisitLogs.SingleAsync();
        Assert.That(openVisit.LeftAt, Is.Null);

        // Leave at 23:00 (inside overnight 22:00-05:00 window) — geofence.js sends "exit"
        var lateNight = new DateTime(2026, 12, 14, 23, 0, 0);
        var leaveAlerts = await svc.HandleGeofenceAsync(place.Id, "exit", lateNight);
        Assert.That(leaveAlerts, Has.Count.EqualTo(1));
        Assert.That(openVisit.LeftAt, Is.EqualTo(lateNight));

        // Unknown place or null/unknown event returns empty without throwing
        var unknownAlerts = await svc.HandleGeofenceAsync(9999, "enter", morning);
        Assert.That(unknownAlerts, Is.Empty);
        var nullEventAlerts = await svc.HandleGeofenceAsync(place.Id, null!, morning);
        Assert.That(nullEventAlerts, Is.Empty);
    }

    [Test]
    public async Task PatternService_RefreshAcceptDismissAndSettingsWork()
    {
        var (db, conn) = TestDbFactory.CreateSqliteDb();
        await using var _ = db;
        using var __ = conn;
        var svc = new PatternService(db);

        // Empty AppSettings defaults to AutoCreate = true
        Assert.That(await svc.GetAutoCreateAsync(), Is.True);

        await svc.SetAutoCreateAsync(false);
        Assert.That(await svc.GetAutoCreateAsync(), Is.False);
        await svc.SetAutoCreateAsync(true);
        Assert.That(await svc.GetAutoCreateAsync(), Is.True);

        var gym = new Place { Name = "Iron Gym", Lat = 14.5, Lng = 121.0, RadiusM = 120, Category = "Gym" };
        db.Places.Add(gym);
        await db.SaveChangesAsync();

        for (var i = 0; i < 3; i++)
        {
            db.VisitLogs.Add(new VisitLog
            {
                PlaceId = gym.Id,
                EnteredAt = DateTime.Now.AddDays(-i - 1),
                LeftAt = DateTime.Now.AddDays(-i - 1).AddHours(1)
            });
        }
        await db.SaveChangesAsync();

        await svc.RefreshAsync();
        await svc.RefreshAsync(); // should not create duplicate pending suggestion
        var suggestions = await db.Suggestions.ToListAsync();
        Assert.That(suggestions, Has.Count.EqualTo(1));
        Assert.That(suggestions[0].Title, Is.EqualTo("Stop by Iron Gym"));

        await svc.AcceptAsync(suggestions[0].Id);
        Assert.That(suggestions[0].Accepted, Is.True);
        var autoReminder = await db.Reminders.SingleAsync();
        Assert.That(autoReminder.Source, Is.EqualTo(ReminderSource.Auto));

        await svc.UndoAutoAsync(autoReminder.Id);
        Assert.That(await db.Reminders.CountAsync(), Is.EqualTo(0));

        // After accepting, RefreshAsync can suggest again if dismissed/accepted, test DismissAsync
        await svc.RefreshAsync();
        var second = await db.Suggestions.Where(s => !s.Accepted).SingleAsync();
        await svc.DismissAsync(second.Id);
        Assert.That(second.Dismissed, Is.True);
    }

    [Test]
    public async Task GeocodingService_SearchAsync_ParsesNominatimJson_AndGuessesCategories()
    {
        Assert.That(GeocodingService.GuessCategory("Supermarket St", "Fresh"), Is.EqualTo("Grocery"));
        Assert.That(GeocodingService.GuessCategory("Main Ave", "Gold's Gym"), Is.EqualTo("Gym"));
        Assert.That(GeocodingService.GuessCategory("My Home", "House"), Is.EqualTo("Home"));
        Assert.That(GeocodingService.GuessCategory("BGC", "Main Office"), Is.EqualTo("Work"));
        Assert.That(GeocodingService.GuessCategory("Park", "Rizal"), Is.EqualTo("Other"));

        var json = """
        [
          { "lat": "14.5547", "lon": "121.0244", "name": "City Supermarket", "display_name": "City Supermarket, Makati, PH" },
          { "lat": "bad", "lon": "121.0", "name": "Invalid" }
        ]
        """;

        var factory = new StubHttpClientFactory(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });

        var svc = new GeocodingService(factory);
        Assert.That(await svc.SearchAsync("   ", CancellationToken.None), Is.Empty);

        var results = await svc.SearchAsync("City Supermarket", CancellationToken.None);
        Assert.That(results, Has.Count.EqualTo(1));
        Assert.That(results[0].Name, Is.EqualTo("City Supermarket"));
        Assert.That(results[0].Category, Is.EqualTo("Grocery"));
        Assert.That(results[0].Lat, Is.EqualTo(14.5547).Within(0.0001));
    }

    [Test]
    public async Task ProfileService_GetAndSaveName_CreatesAndUpdatesTrimmed()
    {
        var (db, conn) = TestDbFactory.CreateSqliteDb();
        await using var _ = db;
        using var __ = conn;
        var svc = new ProfileService(db);

        Assert.That(await svc.GetNameAsync(), Is.Null);

        await svc.SaveNameAsync("  Casey  ");
        Assert.That(await svc.GetNameAsync(), Is.EqualTo("Casey"));

        await svc.SaveNameAsync("Alex");
        Assert.That(await svc.GetNameAsync(), Is.EqualTo("Alex"));
        Assert.That(await db.UserProfiles.CountAsync(), Is.EqualTo(1));
    }

    private sealed class StubHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpResponseMessage _response;
        public StubHttpClientFactory(HttpResponseMessage response) => _response = response;

        public HttpClient CreateClient(string name) => new(new StubHandler(_response));

        private sealed class StubHandler : HttpMessageHandler
        {
            private readonly HttpResponseMessage _response;
            public StubHandler(HttpResponseMessage response) => _response = response;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                => Task.FromResult(_response);
        }
    }
}
