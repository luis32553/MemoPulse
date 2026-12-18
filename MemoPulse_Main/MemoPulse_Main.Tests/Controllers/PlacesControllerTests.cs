using System.Text.Json;
using MemoPulse.Controllers;
using MemoPulse.Models;
using MemoPulse_Main.Tests.TestHelpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse_Main.Tests.Controllers;

public class PlacesControllerTests
{
    [Fact]
    public async Task Index_ReturnsPlacesOrderedByNameWithActiveRemindersOnly()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;

        var zeta = new Place { Name = "Zeta", Lat = 14.5, Lng = 121.0 };
        var alpha = new Place { Name = "Alpha", Lat = 14.6, Lng = 121.1 };
        db.Places.AddRange(zeta, alpha);
        await db.SaveChangesAsync();

        db.Reminders.AddRange(
            new Reminder { Title = "Armed", PlaceId = alpha.Id, Status = ReminderStatus.Armed },
            new Reminder { Title = "Done", PlaceId = alpha.Id, Status = ReminderStatus.Done }
        );
        await db.SaveChangesAsync();

        var controller = new PlacesController(db).WithHttpAndTempData();
        var view = Assert.IsType<ViewResult>(await controller.Index());
        var model = Assert.IsAssignableFrom<List<Place>>(view.Model);

        Assert.Equal(new[] { "Alpha", "Zeta" }, model.Select(p => p.Name).ToArray());
        Assert.Single(model[0].Reminders);
        Assert.Equal("Armed", model[0].Reminders[0].Title);
    }

    [Fact]
    public async Task Data_ReturnsProjectedPlaceJson()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        db.Places.Add(new Place { Name = "Home", Address = "1st St", Lat = 14.5, Lng = 121.0, RadiusM = 200, Category = "Home" });
        await db.SaveChangesAsync();

        var controller = new PlacesController(db).WithHttpAndTempData();
        var json = Assert.IsType<JsonResult>(await controller.Data());

        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(json.Value));
        Assert.Equal(1, doc.RootElement.GetArrayLength());
        Assert.Equal("Home", doc.RootElement[0].GetProperty("Name").GetString());
    }

    [Fact]
    public async Task Delete_RemovesExistingPlaceAndRedirects()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var place = new Place { Name = "Office", Lat = 14.5, Lng = 121.0 };
        db.Places.Add(place);
        await db.SaveChangesAsync();

        var controller = new PlacesController(db).WithHttpAndTempData();

        var res1 = Assert.IsType<RedirectToActionResult>(await controller.Delete(place.Id));
        Assert.Equal(nameof(PlacesController.Index), res1.ActionName);
        Assert.Empty(await db.Places.ToListAsync());

        var res2 = Assert.IsType<RedirectToActionResult>(await controller.Delete(9999));
        Assert.Equal(nameof(PlacesController.Index), res2.ActionName);
    }
}
