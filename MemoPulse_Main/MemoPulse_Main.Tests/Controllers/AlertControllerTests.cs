using MemoPulse.Controllers;
using MemoPulse.Models;
using MemoPulse.Services;
using MemoPulse.ViewModels;
using MemoPulse_Main.Tests.TestHelpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse_Main.Tests.Controllers;

public class AlertControllerTests
{
    [Fact]
    public async Task Index_ReturnsAlertsVmWithNewAlertsAndCompletedToday()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var alertSvc = new AlertService(db);
        var controller = new AlertsController(db, alertSvc).WithHttpAndTempData();

        var rActive = new Reminder { Title = "Active", TriggerType = TriggerType.Time, Time = DateTime.Now.TimeOfDay };
        var rDone = new Reminder { Title = "Done today", Status = ReminderStatus.Done, CompletedAt = DateTime.Now };
        var rDoneYesterday = new Reminder { Title = "Old done", Status = ReminderStatus.Done, CompletedAt = DateTime.Now.AddDays(-1) };
        db.Reminders.AddRange(rActive, rDone, rDoneYesterday);
        await db.SaveChangesAsync();

        db.FiredAlerts.Add(new FiredAlert { ReminderId = rActive.Id, Reason = AlertReason.Time, State = AlertState.New, FiredAt = DateTime.Now });
        await db.SaveChangesAsync();

        var result = await controller.Index();

        var view = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<AlertsVm>(view.Model);
        Assert.Single(vm.New);
        Assert.Single(vm.CompletedToday);
        Assert.Equal(rDone.Id, vm.CompletedToday[0].Id);
    }

    [Fact]
    public async Task Triggered_ReturnsBadRequestForInvalidDto_AndJsonForValidEvent()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var controller = new AlertsController(db, new AlertService(db)).WithHttpAndTempData();

        Assert.IsType<BadRequestObjectResult>(await controller.Triggered(null));
        Assert.IsType<BadRequestObjectResult>(await controller.Triggered(new GeofenceEventDto { PlaceId = 0, Event = "enter" }));
        Assert.IsType<BadRequestObjectResult>(await controller.Triggered(new GeofenceEventDto { PlaceId = 1, Event = "  " }));

        var place = new Place { Name = "Gym", Lat = 14.5, Lng = 121.0 };
        db.Places.Add(place);
        await db.SaveChangesAsync();
        db.Reminders.Add(new Reminder { Title = "Stretch", TriggerType = TriggerType.Place, PlaceId = place.Id, Direction = Direction.Arrive });
        await db.SaveChangesAsync();

        var ok = await controller.Triggered(new GeofenceEventDto { PlaceId = place.Id, Event = "enter" });
        var json = Assert.IsType<JsonResult>(ok);
        Assert.NotNull(json.Value);
    }

    [Fact]
    public async Task Poll_ReturnsJsonResult()
    {
        using var scope = new TestDbScope();
        var controller = new AlertsController(scope.Context, new AlertService(scope.Context)).WithHttpAndTempData();

        var result = await controller.Poll();
        Assert.IsType<JsonResult>(result);
    }

    [Fact]
    public async Task Complete_Snooze_AndDismiss_UpdateAlertStateAndRedirect()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var controller = new AlertsController(db, new AlertService(db)).WithHttpAndTempData();

        var r = new Reminder { Title = "Task", Status = ReminderStatus.Armed };
        db.Reminders.Add(r);
        await db.SaveChangesAsync();

        var a1 = new FiredAlert { ReminderId = r.Id, Reason = AlertReason.Time, State = AlertState.New };
        var a2 = new FiredAlert { ReminderId = r.Id, Reason = AlertReason.Time, State = AlertState.New };
        var a3 = new FiredAlert { ReminderId = r.Id, Reason = AlertReason.Time, State = AlertState.New };
        db.FiredAlerts.AddRange(a1, a2, a3);
        await db.SaveChangesAsync();

        var completeRedirect = Assert.IsType<RedirectToActionResult>(await controller.Complete(a1.Id));
        Assert.Equal(nameof(AlertsController.Index), completeRedirect.ActionName);
        Assert.Equal(AlertState.Completed, a1.State);
        Assert.Equal(ReminderStatus.Done, r.Status);

        var snoozeRedirect = Assert.IsType<RedirectToActionResult>(await controller.Snooze(a2.Id, 99999));
        Assert.Equal(nameof(AlertsController.Index), snoozeRedirect.ActionName);
        Assert.Equal(AlertState.Snoozed, a2.State);
        Assert.NotNull(a2.SnoozedUntil);
        Assert.True((a2.SnoozedUntil!.Value - DateTime.Now).TotalMinutes <= 1441);

        var dismissRedirect = Assert.IsType<RedirectToActionResult>(await controller.Dismiss(a3.Id));
        Assert.Equal(nameof(AlertsController.Index), dismissRedirect.ActionName);
        Assert.Equal(AlertState.Dismissed, a3.State);

        Assert.IsType<RedirectToActionResult>(await controller.Complete(9999));
        Assert.IsType<RedirectToActionResult>(await controller.Snooze(9999, 5));
        Assert.IsType<RedirectToActionResult>(await controller.Dismiss(9999));
    }
}
