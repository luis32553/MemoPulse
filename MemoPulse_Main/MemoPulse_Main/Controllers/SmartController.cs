using MemoPulse.Data;
using MemoPulse.Models;
using MemoPulse.Services;
using MemoPulse.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse.Controllers;

public class SmartController : Controller
{
    private readonly AppDbContext _db;
    private readonly GeminiSuggestionService _gemini;
    private readonly PatternService _patterns;
    private readonly ILogger<SmartController> _logger;

    public SmartController(
        AppDbContext db,
        GeminiSuggestionService gemini,
        PatternService patterns,
        ILogger<SmartController> logger)
    {
        _db = db;
        _gemini = gemini;
        _patterns = patterns;
        _logger = logger;
    }

    public async Task<IActionResult> Index()
    {
        var vm = new SmartVm
        {
            GeminiConfigured = _gemini.IsConfigured,
            ReminderCount = await _db.Reminders.CountAsync(),
            Suggestions = await _db.Suggestions.AsNoTracking()
                .Where(s => !s.Dismissed && !s.Accepted)
                .OrderByDescending(s => s.CreatedAt)
                .Take(20)
                .ToListAsync(),
            ErrorMessage = TempData["SmartError"] as string,
            InfoMessage = TempData["SmartInfo"] as string
        };
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Generate(CancellationToken cancellationToken)
    {
        var reminders = await _db.Reminders.AsNoTracking()
            .OrderByDescending(r => r.CreatedAt)
            .Take(100)
            .ToListAsync(cancellationToken);

        if (reminders.Count == 0)
        {
            TempData["SmartError"] = "Add a few reminders first so Gemini has something to analyze.";
            return RedirectToAction(nameof(Index));
        }

        if (!_gemini.IsConfigured)
        {
            TempData["SmartError"] = "Gemini isn't configured yet. Set the Gemini__ApiKey environment variable, then restart the app.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            var ideas = await _gemini.GenerateAsync(reminders, cancellationToken);
            foreach (var idea in ideas)
            {
                _db.Suggestions.Add(new Suggestion
                {
                    Key = $"gemini-{Guid.NewGuid():N}",
                    Title = idea.Title,
                    Reason = idea.Reason,
                    TriggerSummary = idea.TriggerSummary,
                    PatternType = "Gemini suggestion",
                    TriggerType = TriggerType.Time,
                    Time = idea.Time,
                    RepeatDays = idea.RepeatDays,
                    Priority = Priority.Normal,
                    AutoCreatable = false
                });
            }

            await _db.SaveChangesAsync(cancellationToken);
            TempData["SmartInfo"] = $"Gemini generated {ideas.Count} reminder idea(s). Review them before adding.";
        }
        catch (GeminiSuggestionException ex)
        {
            TempData["SmartError"] = ex.Message;
        }
        catch (HttpRequestException)
        {
            _logger.LogWarning("Gemini request failed because the service could not be reached.");
            TempData["SmartError"] = "Couldn't reach Gemini. Check your connection and try again.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Accept(int id)
    {
        var suggestion = await _db.Suggestions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == id && !s.Dismissed && !s.Accepted);
        if (suggestion is null) return NotFound();

        await _patterns.AcceptAsync(id);
        TempData["SmartInfo"] = "Suggestion added to your reminders.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Dismiss(int id)
    {
        var suggestion = await _db.Suggestions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == id && !s.Dismissed && !s.Accepted);
        if (suggestion is null) return NotFound();

        await _patterns.DismissAsync(id);
        TempData["SmartInfo"] = "Suggestion dismissed.";
        return RedirectToAction(nameof(Index));
    }
}
