using System.Net;
using MemoPulse.Helpers;
using MemoPulse.Models;
using MemoPulse.Services;
using MemoPulse_Main.Tests.TestHelpers;
using Microsoft.Extensions.Configuration;

namespace MemoPulse_Main.Tests.Services;

public class GeminiSuggestionServiceTests
{
    private static IConfiguration BuildConfig(string? apiKey) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(apiKey is null
                ? Array.Empty<KeyValuePair<string, string?>>()
                : new[] { new KeyValuePair<string, string?>("Gemini:ApiKey", apiKey) })
            .Build();

    [Fact]
    public void IsConfigured_ReflectsApiKeyPresence()
    {
        var handler = StubHttpMessageHandler.FromJson(HttpStatusCode.OK, "{}");
        var missing = new GeminiSuggestionService(new HttpClient(handler), BuildConfig(null), new RecordingLogger<GeminiSuggestionService>());
        var blank = new GeminiSuggestionService(new HttpClient(handler), BuildConfig("   "), new RecordingLogger<GeminiSuggestionService>());
        var present = new GeminiSuggestionService(new HttpClient(handler), BuildConfig("secret-key"), new RecordingLogger<GeminiSuggestionService>());

        Assert.False(missing.IsConfigured);
        Assert.False(blank.IsConfigured);
        Assert.True(present.IsConfigured);
    }

    [Fact]
    public async Task GenerateAsync_WhenNotConfigured_ThrowsGeminiSuggestionException()
    {
        var handler = StubHttpMessageHandler.FromJson(HttpStatusCode.OK, "{}");
        var svc = new GeminiSuggestionService(new HttpClient(handler), BuildConfig(null), new RecordingLogger<GeminiSuggestionService>());

        var ex = await Assert.ThrowsAsync<GeminiSuggestionException>(() => svc.GenerateAsync(Array.Empty<Reminder>()));
        Assert.Contains("isn't configured", ex.Message);
    }

    [Fact]
    public async Task GenerateAsync_FiltersInvalidSuggestionsCapsAtThreeAndFormatsTriggerSummary()
    {
        var innerJson = """
        {
          "suggestions": [
            null,
            { "title": " ", "reason": "valid", "time": "08:00", "repeatDays": 1 },
            { "title": "Valid 1", "reason": "Morning stretch", "time": "07:30", "repeatDays": 1 },
            { "title": "Bad time", "reason": "Invalid format", "time": "7:30", "repeatDays": 1 },
            { "title": "Bad repeat", "reason": "Out of range", "time": "08:00", "repeatDays": 128 },
            { "title": "Valid 2", "reason": "Water plants", "time": "18:05", "repeatDays": 5 },
            { "title": "Valid 3", "reason": "Weekly review", "time": "20:00", "repeatDays": 64 },
            { "title": "Valid 4 ignored", "reason": "Over cap", "time": "21:00", "repeatDays": 127 }
          ]
        }
        """;
        var outerJson = System.Text.Json.JsonSerializer.Serialize(new
        {
            candidates = new[]
            {
                new { content = new { parts = new[] { new { text = innerJson } } } }
            }
        });

        var handler = StubHttpMessageHandler.FromJson(HttpStatusCode.OK, outerJson);
        var svc = new GeminiSuggestionService(new HttpClient(handler), BuildConfig("my key+1"), new RecordingLogger<GeminiSuggestionService>());
        var reminders = new[]
        {
            new Reminder { Title = "Run", TriggerType = TriggerType.Time, Time = new TimeSpan(7, 0, 0), RepeatDays = DayMask.Bit(DayOfWeek.Monday) }
        };

        var ideas = await svc.GenerateAsync(reminders);

        Assert.Equal(3, ideas.Count);
        Assert.Equal("Valid 1", ideas[0].Title);
        Assert.Equal("Every Mon at 7:30 AM", ideas[0].TriggerSummary);
        Assert.Equal(new TimeSpan(7, 30, 0), ideas[0].Time);
        Assert.Equal("Valid 2", ideas[1].Title);
        Assert.Equal("Every Mon, Wed at 6:05 PM", ideas[1].TriggerSummary);
        Assert.Equal("Valid 3", ideas[2].Title);
        Assert.Contains("key=my%20key%2B1", handler.LastRequest!.RequestUri!.Query);
    }

    [Fact]
    public async Task GenerateAsync_NonSuccessStatus_LogsWarningAndThrows()
    {
        var handler = StubHttpMessageHandler.FromJson(HttpStatusCode.Unauthorized, "{}");
        var logger = new RecordingLogger<GeminiSuggestionService>();
        var svc = new GeminiSuggestionService(new HttpClient(handler), BuildConfig("bad-key"), logger);

        await Assert.ThrowsAsync<GeminiSuggestionException>(() => svc.GenerateAsync(Array.Empty<Reminder>()));
        Assert.Single(logger.Entries);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"candidates\":[]}")]
    [InlineData("not-json")]
    public async Task GenerateAsync_UnreadableOuterResponse_ThrowsGeminiSuggestionException(string responseBody)
    {
        var handler = StubHttpMessageHandler.FromJson(HttpStatusCode.OK, responseBody);
        var svc = new GeminiSuggestionService(new HttpClient(handler), BuildConfig("k"), new RecordingLogger<GeminiSuggestionService>());

        await Assert.ThrowsAsync<GeminiSuggestionException>(() => svc.GenerateAsync(Array.Empty<Reminder>()));
    }

    [Fact]
    public async Task GenerateAsync_EmptyTextOrInvalidInnerJsonOrZeroValidIdeas_Throws()
    {
        var emptyText = "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"   \"}]}}]}";
        var svc1 = new GeminiSuggestionService(new HttpClient(StubHttpMessageHandler.FromJson(HttpStatusCode.OK, emptyText)), BuildConfig("k"), new RecordingLogger<GeminiSuggestionService>());
        await Assert.ThrowsAsync<GeminiSuggestionException>(() => svc1.GenerateAsync(Array.Empty<Reminder>()));

        var badInner = "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"{not json\"}]}}]}";
        var svc2 = new GeminiSuggestionService(new HttpClient(StubHttpMessageHandler.FromJson(HttpStatusCode.OK, badInner)), BuildConfig("k"), new RecordingLogger<GeminiSuggestionService>());
        await Assert.ThrowsAsync<GeminiSuggestionException>(() => svc2.GenerateAsync(Array.Empty<Reminder>()));

        var zeroValid = "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"{\\\"suggestions\\\":[{\\\"title\\\":\\\"x\\\",\\\"reason\\\":\\\"r\\\",\\\"time\\\":\\\"99:99\\\",\\\"repeatDays\\\":1}]}\"}]}}]}";
        var svc3 = new GeminiSuggestionService(new HttpClient(StubHttpMessageHandler.FromJson(HttpStatusCode.OK, zeroValid)), BuildConfig("k"), new RecordingLogger<GeminiSuggestionService>());
        await Assert.ThrowsAsync<GeminiSuggestionException>(() => svc3.GenerateAsync(Array.Empty<Reminder>()));
    }
}
