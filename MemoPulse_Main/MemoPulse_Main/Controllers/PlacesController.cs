using MemoPulse.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse.Controllers;

public class PlacesController : Controller
{
    private readonly AppDbContext _db;

    public PlacesController(AppDbContext db) => _db = db;

    public IActionResult Index() => View();

    /// <summary>Lightweight list used by the global geofence watcher in wwwroot/js/geofence.js.</summary>
    [HttpGet]
    public async Task<IActionResult> Data()
    {
        var list = await _db.Places
            .Select(p => new { p.Id, p.Name, p.Address, p.Lat, p.Lng, p.RadiusM, p.Category })
            .ToListAsync();
        return Json(list);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var place = await _db.Places.FindAsync(id);
        if (place != null)
        {
            _db.Places.Remove(place);   // reminders keep existing; their PlaceId becomes null
            await _db.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Index));
    }
}
