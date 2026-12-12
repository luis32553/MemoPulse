using MemoPulse.Data;
using MemoPulse.Models;
using MemoPulse.Services;
using MemoPulse.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse.Controllers;

/// <summary>The Today page: list reminders, add, edit, delete, complete, undo.</summary>
public class TodayController : Controller
{
    private readonly AppDbContext _db;
    private readonly ReminderService _reminders;
    private readonly AlertService _alerts;

    public TodayController(AppDbContext db, ReminderService reminders, AlertService alerts)
    {
        _db = db;
        _reminders = reminders;
        _alerts = alerts;
    }

    // ------------------------------------------------------------ READ: the list
    public async Task<IActionResult> Index(string? tab)
    {
        var all = await _db.Reminders.Include(r => r.Place).AsNoTracking().ToListAsync();
        return View(TodayVm.Build(all, DateTime.Now, tab));
    }

    // ------------------------------------------------------------ CREATE: show the empty form
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var vm = new ReminderEditVm { TriggerType = TriggerType.Time };
        await FillPlacesAsync(vm);
        return View("~/Views/Reminders/Edit.cshtml", vm);
    }

    // ------------------------------------------------------------ UPDATE: show the form with data
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var r = await _db.Reminders.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (r == null) return NotFound();

        var vm = ReminderEditVm.From(r);
        await FillPlacesAsync(vm);
        return View("~/Views/Reminders/Edit.cshtml", vm);
    }

    // ------------------------------------------------------------ CREATE + UPDATE: the form posts here
    [HttpPost]
    public async Task<IActionResult> Save(ReminderEditVm vm)
    {
        _reminders.Validate(vm, ModelState);
        if (!ModelState.IsValid)
        {
            await FillPlacesAsync(vm);
            return View("~/Views/Reminders/Edit.cshtml", vm); // redisplay with the error messages
        }

        var isNew = vm.Id == 0;
        var saved = await _reminders.SaveAsync(vm);
        TempData["Msg"] = saved == null ? "That reminder no longer exists."
                        : isNew ? "Reminder added." : "Reminder updated.";
        return RedirectToAction(nameof(Index));
    }

    // ------------------------------------------------------------ DELETE
    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var deleted = await _reminders.DeleteAsync(id);
        TempData["Msg"] = deleted ? "Reminder deleted." : "That reminder no longer exists.";
        return RedirectToAction(nameof(Index));
    }

    // ------------------------------------------------------------ COMPLETE / UNDO
    [HttpPost]
    public async Task<IActionResult> Complete(int id)
    {
        var r = await _db.Reminders.FindAsync(id);
        if (r != null) await _alerts.CompleteReminderAsync(r, DateTime.Now);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Reopen(int id)
    {
        await _reminders.ReopenAsync(id);
        return RedirectToAction(nameof(Index));
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View("~/Views/Shared/Error.cshtml");

    private async Task FillPlacesAsync(ReminderEditVm vm)
    {
        vm.Places = await _db.Places.OrderBy(p => p.Name).ToListAsync();
        if (vm.PlaceId.HasValue) vm.Place = vm.Places.FirstOrDefault(p => p.Id == vm.PlaceId.Value);
    }
}
