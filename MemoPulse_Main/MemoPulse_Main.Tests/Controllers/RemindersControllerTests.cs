using System.Text.Json;
using MemoPulse.Controllers;
using MemoPulse.Models;
using MemoPulse.Services;
using MemoPulse.ViewModels;
using MemoPulse_Main.Tests.TestHelpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse_Main.Tests.Controllers;

public class RemindersControllerTests
{
    private static RemindersController CreateController(TestDbScope scope) =>
        new RemindersController(scope.Context, new ReminderService(scope.Context), new AlertService(scope.Context))
            .WithHttpAndTempData();

    [Fact]
    public async Task Details_ReturnsNotFoundWhenMissingOrViewWhenPresent()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var reminder = new Reminder { Title = "Call mom" };
        db.Reminders.Add(reminder);
        await db.SaveChangesAsync();

        var controller = CreateController(scope);

        Assert.IsType<NotFoundResult>(await controller.Details(9999));
        var view = Assert.IsType<ViewResult>(await controller.Details(reminder.Id));
        Assert.Equal(reminder.Id, Assert.IsType<Reminder>(view.Model).Id);
    }

    [Fact]
    public async Task Complete_TogglePause_AndDelete_MutateStateAndRedirect()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var r = new Reminder { Title = "Task", Status = ReminderStatus.Armed };
        db.Reminders.Add(r);
        await db.SaveChangesAsync();

        var controller = CreateController(scope);

        var pauseRes = Assert.IsType<RedirectToActionResult>(await controller.TogglePause(r.Id));
        Assert.Equal(nameof(RemindersController.Details), pauseRes.ActionName);
        Assert.Equal(ReminderStatus.Paused, r.Status);

        await controller.TogglePause(r.Id);
        Assert.Equal(ReminderStatus.Armed, r.Status);

        var completeRes = Assert.IsType<RedirectToActionResult>(await controller.Complete(r.Id));
        Assert.Equal("Today", completeRes.ControllerName);
        Assert.Equal(ReminderStatus.Done, r.Status);

        await controller.TogglePause(r.Id);
        Assert.Equal(ReminderStatus.Done, r.Status);

        var deleteRes = Assert.IsType<RedirectToActionResult>(await controller.Delete(r.Id));
        Assert.Equal("Today", deleteRes.ControllerName);
        Assert.Empty(await db.Reminders.ToListAsync());
    }

    [Fact]
    public async Task Edit_LoadsExistingRestoresMatchingDraftAndAppliesPlaceId()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var place = new Place { Name = "Clinic", Lat = 14.5, Lng = 121.0 };
        db.Places.Add(place);
        await db.SaveChangesAsync();

        var r = new Reminder { Title = "Checkup" };
        db.Reminders.Add(r);
        await db.SaveChangesAsync();

        var controller = CreateController(scope);

        Assert.IsType<NotFoundResult>(await controller.Edit(9999, null));

        var newView = Assert.IsType<ViewResult>(await controller.Edit(null, place.Id));
        var newVm = Assert.IsType<ReminderEditVm>(newView.Model);
        Assert.Equal(TriggerType.Place, newVm.TriggerType);
        Assert.Equal(place.Id, newVm.PlaceId);
        Assert.Equal("Clinic", newVm.Place!.Name);

        controller.TempData["Draft"] = JsonSerializer.Serialize(new ReminderEditVm { Id = r.Id, Title = "Draft Title" });
        var draftView = Assert.IsType<ViewResult>(await controller.Edit(r.Id, null));
        Assert.Equal("Draft Title", Assert.IsType<ReminderEditVm>(draftView.Model).Title);

        controller.TempData["Draft"] = JsonSerializer.Serialize(new ReminderEditVm { Id = 999, Title = "Wrong Draft" });
        var dbView = Assert.IsType<ViewResult>(await controller.Edit(r.Id, null));
        Assert.Equal("Checkup", Assert.IsType<ReminderEditVm>(dbView.Model).Title);
    }

    [Fact]
    public void PickPlace_SerializesDraftAndRedirectsToChoosePlace()
    {
        using var scope = new TestDbScope();
        var controller = CreateController(scope);

        var vm = new ReminderEditVm { Id = 4, Title = "Pick", PlaceId = 2 };
        var res = Assert.IsType<RedirectToActionResult>(controller.PickPlace(vm));

        Assert.Equal("ChoosePlace", res.ControllerName);
        Assert.Equal("Index", res.ActionName);
        var draftJson = Assert.IsType<string>(controller.TempData["Draft"]);
        Assert.Contains("Pick", draftJson);
    }

    [Fact]
    public async Task Save_ValidatesSavesAndHandlesMissingId()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var place = new Place { Name = "Park", Lat = 14.5, Lng = 121.0 };
        db.Places.Add(place);
        await db.SaveChangesAsync();

        var controller = CreateController(scope);

        var invalidRes = await controller.Save(new ReminderEditVm { Title = "", TriggerType = TriggerType.Place, PlaceId = place.Id });
        var invalidView = Assert.IsType<ViewResult>(invalidRes);
        Assert.Equal("Edit", invalidView.ViewName);
        Assert.Equal("Park", Assert.IsType<ReminderEditVm>(invalidView.Model).Place!.Name);

        controller.ModelState.Clear();
        Assert.IsType<NotFoundResult>(await controller.Save(new ReminderEditVm { Id = 9999, Title = "Missing", TriggerType = TriggerType.Time, Time = new TimeSpan(9, 0, 0) }));

        controller.ModelState.Clear();
        var okRes = await controller.Save(new ReminderEditVm { Title = "Walk", TriggerType = TriggerType.Time, Time = new TimeSpan(9, 0, 0) });
        var redirect = Assert.IsType<RedirectToActionResult>(okRes);
        Assert.Equal(nameof(RemindersController.Details), redirect.ActionName);
    }
}
