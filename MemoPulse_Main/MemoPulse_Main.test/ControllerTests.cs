using System.Net;
using System.Text;
using System.Text.Json;
using MemoPulse.Controllers;
using MemoPulse.Models;
using MemoPulse.Services;
using MemoPulse.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse_Main.test;

[TestFixture]
public class ControllerTests
{
    [Test]
    public async Task TodayController_CrudAndCompleteReopenFlow_Works()
    {
        var (db, conn) = TestDbFactory.CreateSqliteDb();
        await using var _ = db;
        using var __ = conn;

        var ctrl = TestDbFactory.AttachHttpContext(
            new TodayController(db, new ReminderService(db), new AlertService(db)));

        var createResult = await ctrl.Create() as ViewResult;
        Assert.That(createResult, Is.Not.Null);
        Assert.That(createResult!.ViewName, Is.EqualTo("~/Views/Reminders/Edit.cshtml"));

        // Invalid save returns Edit view with model errors
        var invalidSave = await ctrl.Save(new ReminderEditVm { TriggerType = TriggerType.Time }) as ViewResult;
        Assert.That(invalidSave, Is.Not.Null);
        Assert.That(ctrl.ModelState.IsValid, Is.False);

        ctrl.ModelState.Clear();
        var validSave = await ctrl.Save(new ReminderEditVm
        {
            Title = "Check mail",
            TriggerType = TriggerType.Time,
            Time = new TimeSpan(16, 0, 0)
        }) as RedirectToActionResult;
        Assert.That(validSave?.ActionName, Is.EqualTo(nameof(TodayController.Index)));
        Assert.That(ctrl.TempData["Msg"], Is.EqualTo("Reminder added."));

        var reminder = await db.Reminders.SingleAsync();
        var indexResult = await ctrl.Index(null) as ViewResult;
        var vm = indexResult?.Model as TodayVm;
        Assert.That(vm, Is.Not.Null);
        Assert.That(vm!.Upcoming, Has.Count.EqualTo(1));

        await ctrl.Complete(reminder.Id);
        Assert.That(reminder.Status, Is.EqualTo(ReminderStatus.Done));

        await ctrl.Reopen(reminder.Id);
        Assert.That(reminder.Status, Is.EqualTo(ReminderStatus.Armed));

        var editMissing = await ctrl.Edit(9999);
        Assert.That(editMissing, Is.TypeOf<NotFoundResult>());

        var editExisting = await ctrl.Edit(reminder.Id) as ViewResult;
        Assert.That((editExisting?.Model as ReminderEditVm)?.Title, Is.EqualTo("Check mail"));

        await ctrl.Delete(reminder.Id);
        Assert.That(await db.Reminders.CountAsync(), Is.EqualTo(0));
    }

    [Test]
    public async Task RemindersController_DetailsPickPlaceEditSavePauseDelete_Work()
    {
        var (db, conn) = TestDbFactory.CreateSqliteDb();
        await using var _ = db;
        using var __ = conn;

        var place = new Place { Name = "Home", Lat = 14.6, Lng = 121.0, RadiusM = 150, Category = "Home" };
        db.Places.Add(place);
        await db.SaveChangesAsync();

        var ctrl = TestDbFactory.AttachHttpContext(
            new RemindersController(db, new ReminderService(db), new AlertService(db)));

        Assert.That(await ctrl.Details(9999), Is.TypeOf<NotFoundResult>());

        // PickPlace saves draft in TempData, Edit restores it with selected placeId
        var pickRedirect = ctrl.PickPlace(new ReminderEditVm
        {
            Id = 0,
            Title = "Water plants",
            TriggerType = TriggerType.Place
        }) as RedirectToActionResult;
        Assert.That(pickRedirect?.ControllerName, Is.EqualTo("ChoosePlace"));

        var restoredEdit = await ctrl.Edit(null, place.Id) as ViewResult;
        var restoredVm = restoredEdit?.Model as ReminderEditVm;
        Assert.That(restoredVm, Is.Not.Null);
        Assert.That(restoredVm!.Title, Is.EqualTo("Water plants"));
        Assert.That(restoredVm.PlaceId, Is.EqualTo(place.Id));
        Assert.That(restoredVm.TriggerType, Is.EqualTo(TriggerType.Place));

        var saveRedirect = await ctrl.Save(restoredVm) as RedirectToActionResult;
        Assert.That(saveRedirect?.ActionName, Is.EqualTo(nameof(RemindersController.Details)));

        var saved = await db.Reminders.SingleAsync();
        var detailsResult = await ctrl.Details(saved.Id) as ViewResult;
        Assert.That((detailsResult?.Model as Reminder)?.Place?.Name, Is.EqualTo("Home"));

        // Switching from Place to Time clears PlaceId via ReminderService
        await ctrl.Save(new ReminderEditVm
        {
            Id = saved.Id,
            Title = "Water plants",
            TriggerType = TriggerType.Time,
            Time = new TimeSpan(7, 30, 0),
            PlaceId = place.Id
        });
        Assert.That(saved.TriggerType, Is.EqualTo(TriggerType.Time));
        Assert.That(saved.PlaceId, Is.Null);

        var missingSave = await ctrl.Save(new ReminderEditVm
        {
            Id = 9999,
            Title = "Ghost",
            TriggerType = TriggerType.Time,
            Time = new TimeSpan(7, 30, 0)
        });
        Assert.That(missingSave, Is.TypeOf<NotFoundResult>());

        await ctrl.TogglePause(saved.Id);
        Assert.That(saved.Status, Is.EqualTo(ReminderStatus.Paused));
        await ctrl.TogglePause(saved.Id);
        Assert.That(saved.Status, Is.EqualTo(ReminderStatus.Armed));

        await ctrl.Complete(saved.Id);
        Assert.That(saved.Status, Is.EqualTo(ReminderStatus.Done));

        await ctrl.Delete(saved.Id);
        Assert.That(await db.Reminders.CountAsync(), Is.EqualTo(0));
    }

    [Test]
    public async Task AlertsController_PollTriggeredSnoozeDismissComplete_Work()
    {
        var (db, conn) = TestDbFactory.CreateSqliteDb();
        await using var _ = db;
        using var __ = conn;

        var place = new Place { Name = "Store", Lat = 14.6, Lng = 121.0, RadiusM = 150, Category = "Grocery" };
        db.Places.Add(place);
        await db.SaveChangesAsync();

        var reminder = new Reminder { Title = "Buy eggs", TriggerType = TriggerType.Place, PlaceId = place.Id };
        db.Reminders.Add(reminder);
        await db.SaveChangesAsync();

        var ctrl = TestDbFactory.AttachHttpContext(new AlertsController(db, new AlertService(db)));

        Assert.That(await ctrl.Triggered(null), Is.TypeOf<BadRequestObjectResult>());
        Assert.That(await ctrl.Triggered(new GeofenceEventDto { PlaceId = place.Id, Event = "" }), Is.TypeOf<BadRequestObjectResult>());

        var triggeredJson = await ctrl.Triggered(new GeofenceEventDto { PlaceId = place.Id, Event = "enter" }) as JsonResult;
        var triggeredEl = JsonSerializer.SerializeToElement(triggeredJson!.Value);
        Assert.That(triggeredEl.GetProperty("alerts").GetArrayLength(), Is.EqualTo(1));

        var indexResult = await ctrl.Index() as ViewResult;
        var alertsVm = indexResult?.Model as AlertsVm;
        Assert.That(alertsVm?.New, Has.Count.EqualTo(1));
        Assert.That(alertsVm!.JustFired, Is.Not.Null);

        var alertId = alertsVm!.New[0].Id;
        await ctrl.Snooze(alertId, 9999); // clamped to 24*60
        var snoozedAlert = await db.FiredAlerts.FindAsync(alertId);
        Assert.That(snoozedAlert!.State, Is.EqualTo(AlertState.Snoozed));

        await ctrl.Dismiss(alertId);
        Assert.That(snoozedAlert.State, Is.EqualTo(AlertState.Dismissed));

        // Trigger a second alert and complete it
        await ctrl.Triggered(new GeofenceEventDto { PlaceId = place.Id, Event = "enter" });
        var latestAlert = await db.FiredAlerts.OrderByDescending(a => a.Id).FirstAsync();
        await ctrl.Complete(latestAlert.Id);
        Assert.That(latestAlert.State, Is.EqualTo(AlertState.Completed));
        Assert.That(reminder.Status, Is.EqualTo(ReminderStatus.Done));

        var pollJson = await ctrl.Poll() as JsonResult;
        Assert.That(pollJson, Is.Not.Null);
    }

    [Test]
    public async Task PlacesAndChoosePlaceControllers_SearchUseDataAndDelete_Work()
    {
        var (db, conn) = TestDbFactory.CreateSqliteDb();
        await using var _ = db;
        using var __ = conn;

        var emptyGeo = new GeocodingService(new EmptyHttpClientFactory());
        var choose = TestDbFactory.AttachHttpContext(new ChoosePlaceController(db, emptyGeo));
        var places = TestDbFactory.AttachHttpContext(new PlacesController(db));

        var emptyIndex = await places.Index() as ViewResult;
        Assert.That(emptyIndex?.Model as List<Place>, Is.Empty);

        // Invalid coordinates redirect back with PlaceError
        var badUse = await choose.Use(new PlaceInput { Name = "Nowhere", Lat = 0, Lng = 0 }) as RedirectToActionResult;
        Assert.That(badUse?.ActionName, Is.EqualTo(nameof(ChoosePlaceController.Index)));
        Assert.That(choose.TempData["PlaceError"], Is.Not.Null);

        var okUse = await choose.Use(new PlaceInput
        {
            Name = "Greenway Market",
            Address = "123 Main St",
            Lat = 14.55,
            Lng = 121.02,
            RadiusM = 200,
            From = "edit",
            ReminderId = 5
        }) as RedirectToActionResult;
        Assert.That(okUse?.ControllerName, Is.EqualTo("Reminders"));
        Assert.That(okUse?.ActionName, Is.EqualTo("Edit"));

        var savedPlace = await db.Places.SingleAsync();
        Assert.That(savedPlace.Category, Is.EqualTo("Grocery")); // guessed from "Market"

        var searchJson = await choose.Search("Greenway", CancellationToken.None) as JsonResult;
        var searchEl = JsonSerializer.SerializeToElement(searchJson!.Value);
        Assert.That(searchEl.GetProperty("saved").GetArrayLength(), Is.EqualTo(1));

        var dataJson = await places.Data() as JsonResult;
        var dataEl = JsonSerializer.SerializeToElement(dataJson!.Value);
        Assert.That(dataEl.GetArrayLength(), Is.EqualTo(1));

        var populatedIndex = await places.Index() as ViewResult;
        var listedPlaces = populatedIndex?.Model as List<Place>;
        Assert.That(listedPlaces, Has.Count.EqualTo(1));
        Assert.That(listedPlaces![0].Name, Is.EqualTo("Greenway Market"));

        await places.Delete(savedPlace.Id);
        Assert.That(await db.Places.CountAsync(), Is.EqualTo(0));
    }

    [Test]
    public async Task ProfileAndSmartControllers_Work()
    {
        var (db, conn) = TestDbFactory.CreateSqliteDb();
        await using var _ = db;
        using var __ = conn;

        var profile = TestDbFactory.AttachHttpContext(new ProfileController(new ProfileService(db)));

        var initial = await profile.Index() as ViewResult;
        Assert.That((initial?.Model as ProfileVm)?.IsEditing, Is.True);

        profile.ModelState.AddModelError("Name", "Required");
        var invalidPost = await profile.Save(new ProfileVm { Name = "" }) as ViewResult;
        Assert.That((invalidPost?.Model as ProfileVm)?.IsEditing, Is.True);

        profile.ModelState.Clear();
        var validPost = await profile.Save(new ProfileVm { Name = "  Casey " }) as RedirectToActionResult;
        Assert.That(validPost?.ControllerName, Is.EqualTo("Today"));
        Assert.That(profile.TempData["Msg"], Is.EqualTo("Profile saved."));

        var afterSave = await profile.Index() as ViewResult;
        var vm = afterSave?.Model as ProfileVm;
        Assert.That(vm?.Name, Is.EqualTo("Casey"));
        Assert.That(vm?.IsEditing, Is.False);

        var editView = await profile.Edit() as ViewResult;
        Assert.That((editView?.Model as ProfileVm)?.IsEditing, Is.True);

        var smart = TestDbFactory.AttachHttpContext(new SmartController());
        Assert.That(smart.Index(), Is.TypeOf<ViewResult>());

        var today = TestDbFactory.AttachHttpContext(
            new TodayController(db, new ReminderService(db), new AlertService(db)));
        var errorView = today.Error() as ViewResult;
        Assert.That(errorView?.ViewName, Is.EqualTo("~/Views/Shared/Error.cshtml"));
    }

    private sealed class EmptyHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new EmptyHandler());

        private sealed class EmptyHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("[]", Encoding.UTF8, "application/json")
                });
        }
    }
}
