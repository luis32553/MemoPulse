using System.Net;
using System.Text.Json;
using MemoPulse.Controllers;
using MemoPulse.Models;
using MemoPulse.Services;
using MemoPulse.ViewModels;
using MemoPulse_Main.Tests.TestHelpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse_Main.Tests.Controllers;

public class ChoosePlaceControllerTests
{
    private static GeocodingService CreateGeo(string json = "[]") =>
        new(new StubHttpClientFactory(StubHttpMessageHandler.FromJson(HttpStatusCode.OK, json)));

    [Fact]
    public async Task Index_PopulatesViewModelAndSelectedPlace()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var place = new Place { Name = "Home", Lat = 14.5, Lng = 121.0 };
        db.Places.Add(place);
        await db.SaveChangesAsync();

        var controller = new ChoosePlaceController(db, CreateGeo()).WithHttpAndTempData();
        controller.TempData["PlaceError"] = "Sample error";

        var result = await controller.Index("edit", 7, place.Id);
        var view = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<ChoosePlaceVm>(view.Model);

        Assert.Equal("edit", vm.From);
        Assert.Equal(7, vm.ReminderId);
        Assert.Equal("Sample error", vm.Error);
        Assert.Equal(place.Id, vm.Selected!.Id);

        var defaultResult = Assert.IsType<ViewResult>(await controller.Index("other", null, 0));
        var defaultVm = Assert.IsType<ChoosePlaceVm>(defaultResult.Model);
        Assert.Equal("places", defaultVm.From);
        Assert.Null(defaultVm.Selected);
    }

    [Fact]
    public async Task Search_CombinesSavedLikeMatchesAndGeocodedResults()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        db.Places.AddRange(
            new Place { Name = "Alpha Market", Address = "Manila", Lat = 14.5, Lng = 121.0, Category = "Grocery" },
            new Place { Name = "Gym Hub", Address = "Makati", Lat = 14.6, Lng = 121.1, Category = "Gym" }
        );
        await db.SaveChangesAsync();

        var geoJson = """[{"lat":"14.55","lon":"121.02","name":"Market Square","display_name":"Market Square, BGC"}]""";
        var controller = new ChoosePlaceController(db, CreateGeo(geoJson)).WithHttpAndTempData();

        var result = await controller.Search(" Market ", CancellationToken.None);
        var json = Assert.IsType<JsonResult>(result);

        var serialized = JsonSerializer.Serialize(json.Value);
        using var doc = JsonDocument.Parse(serialized);
        Assert.Equal(1, doc.RootElement.GetProperty("saved").GetArrayLength());
        Assert.Equal(1, doc.RootElement.GetProperty("found").GetArrayLength());
    }

    [Fact]
    public async Task Use_ZeroCoordinatesOrInvalidModel_SetsErrorAndRedirectsToIndex()
    {
        using var scope = new TestDbScope();
        var controller = new ChoosePlaceController(scope.Context, CreateGeo()).WithHttpAndTempData();

        var res = await controller.Use(new PlaceInput { Name = "Nowhere", Lat = 0, Lng = 0, From = "edit", ReminderId = 3 });
        var redirect = Assert.IsType<RedirectToActionResult>(res);

        Assert.Equal(nameof(ChoosePlaceController.Index), redirect.ActionName);
        Assert.Equal("Pick a spot on the map and give the place a name.", controller.TempData["PlaceError"]);
    }

    [Fact]
    public async Task Use_CreatesDeduplicatesUpdatesAndRedirectsBasedOnFrom()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var controller = new ChoosePlaceController(db, CreateGeo()).WithHttpAndTempData();

        var createRes = await controller.Use(new PlaceInput
        {
            Name = "  City Supermarket ",
            Address = " 123 Main ",
            Lat = 14.5000,
            Lng = 121.0000,
            RadiusM = 200,
            From = "places"
        });
        var placesRedirect = Assert.IsType<RedirectToActionResult>(createRes);
        Assert.Equal("Places", placesRedirect.ControllerName);
        var created = await db.Places.SingleAsync();
        Assert.Equal("Grocery", created.Category);

        var dupRes = await controller.Use(new PlaceInput
        {
            PlaceId = 0,
            Name = "City Supermarket",
            Address = "Updated Addr",
            Lat = 14.5001,
            Lng = 121.0001,
            RadiusM = 300,
            Category = "Other",
            From = "edit",
            ReminderId = 5
        });
        var editRedirect = Assert.IsType<RedirectToActionResult>(dupRes);
        Assert.Equal("Reminders", editRedirect.ControllerName);
        Assert.Equal("Edit", editRedirect.ActionName);
        Assert.Equal(1, await db.Places.CountAsync());
        Assert.Equal("Other", (await db.Places.SingleAsync()).Category);

        await controller.Use(new PlaceInput
        {
            PlaceId = created.Id,
            Name = "Renamed Place",
            Lat = 14.7,
            Lng = 121.2,
            RadiusM = 150,
            From = "places"
        });
        Assert.Equal("Renamed Place", (await db.Places.FindAsync(created.Id))!.Name);
    }
}
