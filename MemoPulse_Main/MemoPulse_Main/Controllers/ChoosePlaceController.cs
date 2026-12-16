using MemoPulse.Data;
using MemoPulse.Models;
using MemoPulse.Services;
using MemoPulse.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse.Controllers;

public class ChoosePlaceController : Controller
{
    private readonly AppDbContext _db;
    private readonly GeocodingService _geo;

    public ChoosePlaceController(AppDbContext db, GeocodingService geo)
    {
        _db = db;
        _geo = geo;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? from, int? reminderId, int? placeId)
    {
        TempData.Keep("Draft");   // the half-filled Edit reminder form is waiting for us

        var vm = new ChoosePlaceVm
        {
            From = from == "edit" ? "edit" : "places",
            ReminderId = reminderId,
            Error = TempData["PlaceError"] as string
        };
        if (placeId is int pid && pid > 0) vm.Selected = await _db.Places.FindAsync(pid);
        return View(vm);
    }

    /// <summary>Search box: saved places first, then OpenStreetMap results.</summary>
    [HttpGet]
    public async Task<IActionResult> Search(string? q, CancellationToken ct)
    {
        q = q?.Trim() ?? "";

        var savedQuery = _db.Places.AsQueryable();
        if (q.Length > 0)
            savedQuery = savedQuery.Where(p => EF.Functions.Like(p.Name, "%" + q + "%") || EF.Functions.Like(p.Address, "%" + q + "%"));

        var savedRows = await savedQuery.OrderBy(p => p.Name).Take(5)
            .Select(p => new { p.Id, p.Name, p.Address, p.Lat, p.Lng, p.Category, p.RadiusM })
            .ToListAsync(ct);
        var saved = savedRows.Select(p => new GeoResult(p.Name, p.Address, p.Lat, p.Lng, p.Category, p.Id, p.RadiusM)).ToList();

        var found = await _geo.SearchAsync(q, ct);
        return Json(new { saved, found });
    }

    [HttpPost]
    public async Task<IActionResult> Use(PlaceInput input)
    {
        TempData.Keep("Draft");

        if (!ModelState.IsValid || (input.Lat == 0 && input.Lng == 0))
        {
            TempData["PlaceError"] = "Pick a spot on the map and give the place a name.";
            return RedirectToAction(nameof(Index), new
            {
                from = input.From,
                reminderId = input.ReminderId,
                placeId = input.PlaceId > 0 ? input.PlaceId : (int?)null
            });
        }

        Place place;
        if (input.PlaceId > 0 && await _db.Places.FindAsync(input.PlaceId) is Place existing)
        {
            place = existing;
        }
        else
        {
            var name = input.Name.Trim();
            var dup = await _db.Places.FirstOrDefaultAsync(p =>
                p.Name == name && Math.Abs(p.Lat - input.Lat) < 0.0005 && Math.Abs(p.Lng - input.Lng) < 0.0005);
            place = dup ?? new Place();
            if (place.Id == 0) _db.Places.Add(place);
        }

        place.Name = input.Name.Trim();
        place.Address = input.Address?.Trim() ?? "";
        place.Lat = input.Lat;
        place.Lng = input.Lng;
        place.RadiusM = input.RadiusM;
        place.Category = string.IsNullOrWhiteSpace(input.Category)
            ? GeocodingService.GuessCategory("", place.Name)
            : input.Category!;

        await _db.SaveChangesAsync();

        if (input.From == "edit")
            return RedirectToAction("Edit", "Reminders", new { id = input.ReminderId, placeId = place.Id });

        return RedirectToAction("Index", "Places");
    }
}
