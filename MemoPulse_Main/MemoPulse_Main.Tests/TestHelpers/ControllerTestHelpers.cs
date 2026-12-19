using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Logging;

namespace MemoPulse_Main.Tests.TestHelpers;

public sealed class StubTempDataProvider : ITempDataProvider
{
    private IDictionary<string, object?> _data = new Dictionary<string, object?>();

    public IDictionary<string, object?> LoadTempData(HttpContext context) =>
        new Dictionary<string, object?>(_data);

    public void SaveTempData(HttpContext context, IDictionary<string, object?> values) =>
        _data = new Dictionary<string, object?>(values);
}

public static class ControllerTestExtensions
{
    public static T WithHttpAndTempData<T>(this T controller) where T : Controller
    {
        var httpContext = new DefaultHttpContext();
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        controller.TempData = new TempDataDictionary(httpContext, new StubTempDataProvider());
        return controller;
    }
}

public sealed class RecordingLogger<T> : ILogger<T>
{
    public List<(LogLevel Level, string Message)> Entries { get; } = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        Entries.Add((logLevel, formatter(state, exception)));
    }
}
