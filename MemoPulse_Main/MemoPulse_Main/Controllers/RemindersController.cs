using System.Text.Json;
using MemoPulse.Data;
using MemoPulse.Helpers;
using MemoPulse.Models;
using MemoPulse.Services;
using MemoPulse.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse.Controllers;

/// <summary>Covers two pages: Reminder detail and Edit reminder.</summary>
public class RemindersController : Controller
{
    private const string DraftKey = "Draft";

    private readonly AppDbContext _db;
    private readonly AlertService _alerts;

    public RemindersController(AppDbContext db, AlertService alerts)
    {
        _db = db;
        _alerts = alerts;
    }

    // ------------------------------------------------------------ Reminder detail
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

    // ------------------------------------------------------------ Edit reminder
    [HttpGet]
    public async Task<IActionResult> Edit(int? id, int? placeId)
    {
        ReminderEditVm? vm = null;

        // Coming back from "Choose a place": restore what the user had typed.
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

    /// <summary>Saves the draft in TempData, then lets the user pick a place.</summary>
    [HttpPost]
    public IActionResult PickPlace(ReminderEditVm vm)
    {
        TempData[DraftKey] = JsonSerializer.Serialize(vm);
        return RedirectToAction("Index", "ChoosePlace", new { from = "edit", reminderId = vm.Id, placeId = vm.PlaceId });
    }

    [HttpPost]
    public async Task<IActionResult> Save(ReminderEditVm vm)
    {
        if (vm.TriggerType == TriggerType.Place && vm.PlaceId == null)
            ModelState.AddModelError(nameof(vm.PlaceId), "Choose a place for this reminder.");
        if (vm.TriggerType == TriggerType.Time && vm.Time == null)
            ModelState.AddModelError(nameof(vm.Time), "Pick a time.");
        if (vm.TriggerType == TriggerType.Place && vm.UseWindow && (vm.WindowStart == null || vm.WindowEnd == null))
            ModelState.AddModelError(nameof(vm.WindowStart), "Set both a start and an end for the window, or turn it off.");

        if (!ModelState.IsValid)
        {
            vm.Place = vm.PlaceId.HasValue ? await _db.Places.FindAsync(vm.PlaceId.Value) : null;
            return View("Edit", vm);
        }

        Reminder r;
        if (vm.Id > 0 && await _db.Reminders.FindAsync(vm.Id) is Reminder existing)
        {
            r = existing;
        }
        else
        {
            r = new Reminder();
            _db.Reminders.Add(r);
        }

        r.Title = vm.Title.Trim();
        r.Notes = string.IsNullOrWhiteSpace(vm.Notes) ? null : vm.Notes.Trim();
        r.TriggerType = vm.TriggerType;
        r.PlaceId = vm.PlaceId;
        r.Direction = vm.Direction;
        r.Priority = vm.Priority;
        r.RepeatDays = DayMask.FromDays(vm.Days);
        r.DueDate = vm.DueDate?.Date;

        if (vm.TriggerType == TriggerType.Time)
        {
            r.Time = vm.Time;
            r.WindowStart = null;
            r.WindowEnd = null;
        }
        else
        {
            r.Time = null;
            r.WindowStart = vm.UseWindow ? vm.WindowStart : null;
            r.WindowEnd = vm.UseWindow ? vm.WindowEnd : null;
        }

        // Editing a finished reminder re-arms it.
        if (r.Status == ReminderStatus.Done) { r.Status = ReminderStatus.Armed; r.CompletedAt = null; }

        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Details), new { id = r.Id });
    }
}
