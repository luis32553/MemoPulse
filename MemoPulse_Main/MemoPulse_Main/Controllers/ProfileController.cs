using MemoPulse.Services;
using MemoPulse.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace MemoPulse.Controllers;

public class ProfileController : Controller
{
    private readonly ProfileService _profile;

    public ProfileController(ProfileService profile) => _profile = profile;

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var name = await _profile.GetNameAsync();
        return View(new ProfileVm { Name = name ?? "", IsEditing = string.IsNullOrWhiteSpace(name) });
    }

    [HttpGet]
    public async Task<IActionResult> Edit()
    {
        return View("Index", new ProfileVm
        {
            Name = await _profile.GetNameAsync() ?? "",
            IsEditing = true
        });
    }

    [HttpPost]
    public async Task<IActionResult> Save(ProfileVm vm)
    {
        vm.Name = vm.Name?.Trim() ?? "";
        if (!ModelState.IsValid)
        {
            vm.IsEditing = true;
            return View("Index", vm);
        }

        await _profile.SaveNameAsync(vm.Name);
        TempData["Msg"] = "Profile saved.";
        return RedirectToAction("Index", "Today");
    }
}
