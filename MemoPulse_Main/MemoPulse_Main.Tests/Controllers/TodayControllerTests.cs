using MemoPulse.Controllers;
using MemoPulse.Models;
using MemoPulse.Services;
using MemoPulse.ViewModels;
using MemoPulse_Main.Tests.TestHelpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse_Main.Tests.Controllers;

public class TodayControllerTests
{
    private static TodayController CreateController(TestDbScope scope) =>
        new TodayController(scope.Context, new ReminderService(scope.Context), new AlertService(scope.Context))
            .WithHttpAndTempData();

    [Fact]
    public async Task Index_ReturnsTodayVmWithTab()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        db.Reminders.Add(new Reminder { Title = "Daily", Status = ReminderStatus.Armed });
        await db.SaveChangesAsync();

        var controller = CreateController(scope);
        var view = Assert.IsType<ViewResult>(await controller.Index("all"));
        var vm = Assert.IsType<TodayVm>(view.Model);

        Assert.Equal("all", vm.Tab);
        Assert.Single(vm.Upcoming);
    }

    [Fact]
    public async Task Create_AndEdit_PopulatePlacesAndHandleNotFound()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var place = new Place { Name = "Gym", Lat = 14.5, Lng = 121.0 };
        db.Places.Add(place);
        await db.SaveChangesAsync();

        var r = new Reminder { Title = "Run", TriggerType = TriggerType.Place, PlaceId = place.Id };
        db.Reminders.Add(r);
        await db.SaveChangesAsync();

        var controller = CreateController(scope);

        var createView = Assert.IsType<ViewResult>(await controller.Create());
        Assert.Equal("~/Views/Reminders/Edit.cshtml", createView.ViewName);
        var createVm = Assert.IsType<ReminderEditVm>(createView.Model);
        Assert.Equal(TriggerType.Time, createVm.TriggerType);
        Assert.Single(createVm.Places);

        Assert.IsType<NotFoundResult>(await controller.Edit(9999));

        var editView = Assert.IsType<ViewResult>(await controller.Edit(r.Id));
        var editVm = Assert.IsType<ReminderEditVm>(editView.Model);
        Assert.Equal("Run", editVm.Title);
        Assert.Equal("Gym", editVm.Place!.Name);
    }

    [Fact]
    public async Task Save_ValidatesCreatesUpdatesAndHandlesMissingReminder()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        db.Places.Add(new Place { Name = "Home", Lat = 14.5, Lng = 121.0 });
        await db.SaveChangesAsync();

        var controller = CreateController(scope);

        var invalidView = Assert.IsType<ViewResult>(await controller.Save(new ReminderEditVm { Title = "", TriggerType = TriggerType.Time }));
        Assert.Equal("~/Views/Reminders/Edit.cshtml", invalidView.ViewName);
        Assert.Single(Assert.IsType<ReminderEditVm>(invalidView.Model).Places);

        controller.ModelState.Clear();
        var createRedirect = Assert.IsType<RedirectToActionResult>(await controller.Save(new ReminderEditVm
        {
            Title = "New",
            TriggerType = TriggerType.Time,
            Time = new TimeSpan(8, 0, 0)
        }));
        Assert.Equal(nameof(TodayController.Index), createRedirect.ActionName);
        Assert.Equal("Reminder added.", controller.TempData["Msg"]);

        var created = await db.Reminders.SingleAsync();

        controller.ModelState.Clear();
        await controller.Save(new ReminderEditVm
        {
            Id = created.Id,
            Title = "Updated",
            TriggerType = TriggerType.Time,
            Time = new TimeSpan(9, 0, 0)
        });
        Assert.Equal("Reminder updated.", controller.TempData["Msg"]);

        controller.ModelState.Clear();
        await controller.Save(new ReminderEditVm
        {
            Id = 9999,
            Title = "Gone",
            TriggerType = TriggerType.Time,
            Time = new TimeSpan(9, 0, 0)
        });
        Assert.Equal("That reminder no longer exists.", controller.TempData["Msg"]);
    }

    [Fact]
    public async Task Delete_Complete_Reopen_AndError_BehaveAsExpected()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var r = new Reminder { Title = "Task" };
        db.Reminders.Add(r);
        await db.SaveChangesAsync();

        var controller = CreateController(scope);

        await controller.Complete(r.Id);
        Assert.Equal(ReminderStatus.Done, r.Status);

        await controller.Reopen(r.Id);
        Assert.Equal(ReminderStatus.Armed, r.Status);
        Assert.Null(r.CompletedAt);

        await controller.Delete(r.Id);
        Assert.Equal("Reminder deleted.", controller.TempData["Msg"]);

        await controller.Delete(r.Id);
        Assert.Equal("That reminder no longer exists.", controller.TempData["Msg"]);

        var errorView = Assert.IsType<ViewResult>(controller.Error());
        Assert.Equal("~/Views/Shared/Error.cshtml", errorView.ViewName);
    }
}
