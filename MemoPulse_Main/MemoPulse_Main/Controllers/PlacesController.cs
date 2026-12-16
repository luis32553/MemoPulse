using MemoPulse.Data;
using MemoPulse.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse.Controllers;

public class PlacesController : Controller
{
    private readonly AppDbContext _db;

    public PlacesController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var places = await _db.Places
            .Include(p => p.Reminders.Where(r => r.Status != ReminderStatus.Done))
            .OrderBy(p => p.Name)
            .AsNoTracking()
            .ToListAsync();
        return View(places);
    }

    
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
            _db.Places.Remove(place);   
            await _db.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Index));
    }
}
