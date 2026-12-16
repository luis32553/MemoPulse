using MemoPulse.Data;
using MemoPulse.Helpers;
using MemoPulse.Models;
using MemoPulse.ViewModels;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MemoPulse.Services;

public class ReminderService
{
    private readonly AppDbContext _db;

    public ReminderService(AppDbContext db) => _db = db;

    public void Validate(ReminderEditVm vm, ModelStateDictionary modelState)
    {
        if (string.IsNullOrWhiteSpace(vm.Title))
            modelState.AddModelError(nameof(vm.Title), "Enter a title.");
        if (vm.TriggerType == TriggerType.Place && vm.PlaceId is null)
            modelState.AddModelError(nameof(vm.PlaceId), "Choose a place.");
        if (vm.TriggerType == TriggerType.Time && vm.Time is null)
            modelState.AddModelError(nameof(vm.Time), "Pick a time.");
        if (vm.TriggerType == TriggerType.Place && vm.UseWindow &&
            (!vm.WindowStart.HasValue || !vm.WindowEnd.HasValue))
            modelState.AddModelError(nameof(vm.WindowStart), "Set both ends of the window.");
    }

    public async Task<Reminder?> SaveAsync(ReminderEditVm vm)
    {
        Reminder? r;
        if (vm.Id > 0)
        {
            r = await _db.Reminders.FindAsync(vm.Id);
            if (r is null) return null;
        }
        else
        {
            r = new Reminder();
            _db.Reminders.Add(r);
        }

        r.Title = vm.Title.Trim();
        r.Notes = string.IsNullOrWhiteSpace(vm.Notes) ? null : vm.Notes.Trim();
        r.TriggerType = vm.TriggerType;
        r.PlaceId = vm.TriggerType == TriggerType.Place ? vm.PlaceId : null;
        r.Direction = vm.Direction;
        r.Priority = vm.Priority;
        r.RepeatDays = DayMask.FromDays(vm.Days);
        r.DueDate = vm.TriggerType == TriggerType.Time ? vm.DueDate?.Date : null;
        r.Time = vm.TriggerType == TriggerType.Time ? vm.Time : null;
        r.WindowStart = vm.TriggerType == TriggerType.Place && vm.UseWindow ? vm.WindowStart : null;
        r.WindowEnd = vm.TriggerType == TriggerType.Place && vm.UseWindow ? vm.WindowEnd : null;

        if (r.Status == ReminderStatus.Done)
        {
            r.Status = ReminderStatus.Armed;
            r.CompletedAt = null;
        }

        await _db.SaveChangesAsync();
        return r;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var r = await _db.Reminders.FindAsync(id);
        if (r is null) return false;
        _db.Reminders.Remove(r);
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task ReopenAsync(int id)
    {
        var r = await _db.Reminders.FindAsync(id);
        if (r is null) return;
        r.Status = ReminderStatus.Armed;
        r.CompletedAt = null;
        await _db.SaveChangesAsync();
    }
}
