using System.Net;
using MemoPulse.Controllers;
using MemoPulse.Models;
using MemoPulse.Services;
using MemoPulse.ViewModels;
using MemoPulse_Main.Tests.TestHelpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace MemoPulse_Main.Tests.Controllers;

public class SmartControllerTests
{
    private static GeminiSuggestionService CreateGemini(string? apiKey, HttpMessageHandler handler)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(apiKey is null
                ? Array.Empty<KeyValuePair<string, string?>>()
                : new[] { new KeyValuePair<string, string?>("Gemini:ApiKey", apiKey) })
            .Build();
        return new GeminiSuggestionService(new HttpClient(handler), config, new RecordingLogger<GeminiSuggestionService>());
    }

    [Fact]
    public async Task Index_PopulatesActiveSuggestionsOnlyAndMessages()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        db.Reminders.Add(new Reminder { Title = "R1" });
        db.Suggestions.AddRange(
            new Suggestion { Key = "a", Title = "Active", Dismissed = false, Accepted = false },
            new Suggestion { Key = "b", Title = "Dismissed", Dismissed = true },
            new Suggestion { Key = "c", Title = "Accepted", Accepted = true }
        );
        await db.SaveChangesAsync();

        var gemini = CreateGemini("key", StubHttpMessageHandler.FromJson(HttpStatusCode.OK, "{}"));
        var controller = new SmartController(db, gemini, new PatternService(db), new RecordingLogger<SmartController>())
            .WithHttpAndTempData();
        controller.TempData["SmartError"] = "err";
        controller.TempData["SmartInfo"] = "info";

        var view = Assert.IsType<ViewResult>(await controller.Index());
        var vm = Assert.IsType<SmartVm>(view.Model);

        Assert.True(vm.GeminiConfigured);
        Assert.Equal(1, vm.ReminderCount);
        Assert.Single(vm.Suggestions);
        Assert.Equal("Active", vm.Suggestions[0].Title);
        Assert.Equal("err", vm.ErrorMessage);
        Assert.Equal("info", vm.InfoMessage);
    }

    [Fact]
    public async Task Generate_GuardsEmptyRemindersAndMissingConfig()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var gemini = CreateGemini(null, StubHttpMessageHandler.FromJson(HttpStatusCode.OK, "{}"));
        var controller = new SmartController(db, gemini, new PatternService(db), new RecordingLogger<SmartController>())
            .WithHttpAndTempData();

        var r1 = Assert.IsType<RedirectToActionResult>(await controller.Generate(CancellationToken.None));
        Assert.Equal(nameof(SmartController.Index), r1.ActionName);
        Assert.Contains("Add a few reminders first", controller.TempData["SmartError"] as string);

        db.Reminders.Add(new Reminder { Title = "Water plants" });
        await db.SaveChangesAsync();
        await controller.Generate(CancellationToken.None);
        Assert.Contains("isn't configured", controller.TempData["SmartError"] as string);
    }

    [Fact]
    public async Task Generate_SavesSuggestionsOnSuccessAndHandlesExceptions()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        db.Reminders.Add(new Reminder { Title = "Water plants" });
        await db.SaveChangesAsync();

        var validOuter = """
        {"candidates":[{"content":{"parts":[{"text":"{\"suggestions\":[{\"title\":\"Fertilize\",\"reason\":\"Monthly care\",\"time\":\"09:00\",\"repeatDays\":1}]}"}]}}]}
        """;
        var okGemini = CreateGemini("key", StubHttpMessageHandler.FromJson(HttpStatusCode.OK, validOuter));
        var controller = new SmartController(db, okGemini, new PatternService(db), new RecordingLogger<SmartController>())
            .WithHttpAndTempData();

        await controller.Generate(CancellationToken.None);
        Assert.Equal("Gemini generated 1 reminder idea(s). Review them before adding.", controller.TempData["SmartInfo"]);
        var saved = await db.Suggestions.SingleAsync();
        Assert.Equal("Fertilize", saved.Title);
        Assert.False(saved.AutoCreatable);

        var badStatusGemini = CreateGemini("key", StubHttpMessageHandler.FromJson(HttpStatusCode.BadRequest, "{}"));
        var c2 = new SmartController(db, badStatusGemini, new PatternService(db), new RecordingLogger<SmartController>())
            .WithHttpAndTempData();
        await c2.Generate(CancellationToken.None);
        Assert.Contains("Gemini couldn't generate suggestions", c2.TempData["SmartError"] as string);

        var networkHandler = new StubHttpMessageHandler((_, _) => throw new HttpRequestException("offline"));
        var networkGemini = CreateGemini("key", networkHandler);
        var logger = new RecordingLogger<SmartController>();
        var c3 = new SmartController(db, networkGemini, new PatternService(db), logger).WithHttpAndTempData();
        await c3.Generate(CancellationToken.None);
        Assert.Contains("Couldn't reach Gemini", c3.TempData["SmartError"] as string);
        Assert.Single(logger.Entries);
    }

    [Fact]
    public async Task Accept_AndDismiss_ReturnNotFoundIfInactiveOrMissing_AndUpdateStateWhenActive()
    {
        using var scope = new TestDbScope();
        var db = scope.Context;
        var s1 = new Suggestion { Key = "k1", Title = "S1" };
        var s2 = new Suggestion { Key = "k2", Title = "S2" };
        var inactive = new Suggestion { Key = "k3", Title = "S3", Dismissed = true };
        db.Suggestions.AddRange(s1, s2, inactive);
        await db.SaveChangesAsync();

        var gemini = CreateGemini(null, StubHttpMessageHandler.FromJson(HttpStatusCode.OK, "{}"));
        var controller = new SmartController(db, gemini, new PatternService(db), new RecordingLogger<SmartController>())
            .WithHttpAndTempData();

        Assert.IsType<NotFoundResult>(await controller.Accept(9999));
        Assert.IsType<NotFoundResult>(await controller.Accept(inactive.Id));
        Assert.IsType<NotFoundResult>(await controller.Dismiss(inactive.Id));

        var acceptRes = Assert.IsType<RedirectToActionResult>(await controller.Accept(s1.Id));
        Assert.Equal(nameof(SmartController.Index), acceptRes.ActionName);
        Assert.Equal("Suggestion added to your reminders.", controller.TempData["SmartInfo"]);
        Assert.True((await db.Suggestions.FindAsync(s1.Id))!.Accepted);
        Assert.Single(await db.Reminders.ToListAsync());

        var dismissRes = Assert.IsType<RedirectToActionResult>(await controller.Dismiss(s2.Id));
        Assert.Equal(nameof(SmartController.Index), dismissRes.ActionName);
        Assert.Equal("Suggestion dismissed.", controller.TempData["SmartInfo"]);
        Assert.True((await db.Suggestions.FindAsync(s2.Id))!.Dismissed);
    }
}
