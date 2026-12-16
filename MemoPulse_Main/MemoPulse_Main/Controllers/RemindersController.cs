using System.Text.Json;
using MemoPulse.Data;
using MemoPulse.Models;
using MemoPulse.Services;
using MemoPulse.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse.Controllers;


public class RemindersController : Controller
{
    private const string DraftKey = "Draft";

    private readonly AppDbContext _db;
    private readonly ReminderService _reminders;
    private readonly AlertService _alerts;

    public RemindersController(AppDbContext db, ReminderService reminders, AlertService alerts)
    {
        _db = db;
        _reminders = reminders;
        _alerts = alerts;
    }

    
    public async Task<IActionResult> Details(int id)
    {
        var r = await _db.Reminders.Include(x => x.Place).FirstOrDefaultAsync(x => x.Id == id);
        if (r == null) return NotFound();
        return View(r);
    }

    [HttpPost]
    public async Task<IActionResult> Complete(int id)
    {
        var r = await _db.Reminders.FindAsync(id);
        if (r != null) await _alerts.CompleteReminderAsync(r, DateTime.Now);
        return RedirectToAction("Index", "Today");
    }

    [HttpPost]
    public async Task<IActionResult> TogglePause(int id)
    {
        var r = await _db.Reminders.FindAsync(id);
        if (r != null && r.Status != ReminderStatus.Done)
        {
            r.Status = r.Status == ReminderStatus.Paused ? ReminderStatus.Armed : ReminderStatus.Paused;
            await _db.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var r = await _db.Reminders.FindAsync(id);
        if (r != null)
        {
            _db.Reminders.Remove(r);
            await _db.SaveChangesAsync();
        }
        return RedirectToAction("Index", "Today");
    }

    
    [HttpGet]
    public async Task<IActionResult> Edit(int? id, int? placeId)
    {
        ReminderEditVm? vm = null;

        
        if (TempData[DraftKey] is string json)
        {
            var draft = JsonSerializer.Deserialize<ReminderEditVm>(json);
            if (draft != null && draft.Id == (id ?? 0)) vm = draft;
        }

        if (vm == null)
        {
            if (id is int rid && rid > 0)
            {
                var r = await _db.Reminders.Include(x => x.Place).AsNoTracking().FirstOrDefaultAsync(x => x.Id == rid);
                if (r == null) return NotFound();
                vm = ReminderEditVm.From(r);
            }
            else
            {
                vm = new ReminderEditVm();
            }
        }

        if (placeId.HasValue)
        {
            vm.PlaceId = placeId;
            vm.TriggerType = TriggerType.Place;
        }

        vm.Place = vm.PlaceId.HasValue ? await _db.Places.FindAsync(vm.PlaceId.Value) : null;
        return View(vm);
    }

    
    [HttpPost]
    public IActionResult PickPlace(ReminderEditVm vm)
    {
        TempData[DraftKey] = JsonSerializer.Serialize(vm);
        return RedirectToAction("Index", "ChoosePlace", new { from = "edit", reminderId = vm.Id, placeId = vm.PlaceId });
    }

    [HttpPost]
    public async Task<IActionResult> Save(ReminderEditVm vm)
    {
        _reminders.Validate(vm, ModelState);
        if (!ModelState.IsValid)
        {
            vm.Place = vm.PlaceId.HasValue ? await _db.Places.FindAsync(vm.PlaceId.Value) : null;
            return View("Edit", vm);
        }

        var saved = await _reminders.SaveAsync(vm);
        if (saved is null) return NotFound();
        return RedirectToAction(nameof(Details), new { id = saved.Id });
    }
}
