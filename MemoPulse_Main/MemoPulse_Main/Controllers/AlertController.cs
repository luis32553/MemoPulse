using MemoPulse.Data;
using MemoPulse.Models;
using MemoPulse.Services;
using MemoPulse.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse.Controllers;

public class AlertsController : Controller
{
    private readonly AppDbContext _db;
    private readonly AlertService _alerts;

    public AlertsController(AppDbContext db, AlertService alerts)
    {
        _db = db;
        _alerts = alerts;
    }

    public async Task<IActionResult> Index()
    {
        var now = DateTime.Now;
        var justFired = await _alerts.PollAsync(now);   // opening the page also catches anything that just became due

        var today = now.Date;
        var vm = new AlertsVm
        {
            Now = now,
            JustFired = justFired,
            New = await _db.FiredAlerts
                .Include(a => a.Reminder).ThenInclude(r => r.Place)
                .Where(a => a.State == AlertState.New)
                .OrderByDescending(a => a.FiredAt)
                .ToListAsync(),
            CompletedToday = await _db.Reminders
                .Where(r => r.CompletedAt != null && r.CompletedAt >= today)
                .OrderByDescending(r => r.CompletedAt)
                .ToListAsync()
        };
        return View(vm);
    }

    // ------------------------------------------------ called by wwwroot/js/geofence.js

    /// <summary>The browser says the user entered or left a place.</summary>
    [HttpPost]
    public async Task<IActionResult> Triggered([FromBody] GeofenceEventDto? dto)
    {
        if (dto is null || dto.PlaceId <= 0 || string.IsNullOrWhiteSpace(dto.Event))
            return BadRequest(new { error = "Invalid geofence event." });

        var alerts = await _alerts.HandleGeofenceAsync(dto.PlaceId, dto.Event, DateTime.Now);
        return Json(new { alerts });
    }

    /// <summary>Periodic check for due time reminders and finished snoozes.</summary>
    [HttpPost]
    public async Task<IActionResult> Poll()
    {
        var alerts = await _alerts.PollAsync(DateTime.Now);
        return Json(new { alerts });
    }

    // ------------------------------------------------ buttons on the Alerts page

    [HttpPost]
    public async Task<IActionResult> Complete(int id)
    {
        var alert = await _db.FiredAlerts.Include(a => a.Reminder).FirstOrDefaultAsync(a => a.Id == id);
        if (alert != null)
        {
            alert.State = AlertState.Completed;
            await _alerts.CompleteReminderAsync(alert.Reminder, DateTime.Now);
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Snooze(int id, int minutes)
    {
        var alert = await _db.FiredAlerts.FindAsync(id);
        if (alert != null)
        {
            alert.State = AlertState.Snoozed;
            alert.SnoozedUntil = DateTime.Now.AddMinutes(Math.Clamp(minutes, 1, 24 * 60));
            await _db.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Dismiss(int id)
    {
        var alert = await _db.FiredAlerts.FindAsync(id);
        if (alert != null)
        {
            alert.State = AlertState.Dismissed;
            await _db.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Index));
    }
}
