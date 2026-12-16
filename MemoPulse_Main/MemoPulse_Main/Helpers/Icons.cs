using Microsoft.AspNetCore.Html;

namespace MemoPulse.Helpers;

public static class Icons
{
    private static readonly HashSet<string> Known = new(StringComparer.Ordinal)
    {
        "back", "bell", "calendar", "check", "check-circle", "chevron", "clock",
        "edit", "flag", "home", "list", "login", "map", "nav", "pause", "pin",
        "plus", "radar", "repeat", "search", "shield", "sparkles", "trash",
        "walk", "bag", "x", "alarm"
    };

    public static IHtmlContent Get(string name, int size)
    {
        name = Known.Contains(name) ? name : "pin";
        var icon = name switch
        {
            "alarm" => "<circle cx=\"12\" cy=\"13\" r=\"8\"/><path d=\"M12 9v4l2 2M5 3 2 6M19 3l3 3M10 2h4\"/>",
            "back" => "<path d=\"M19 12H5M12 19l-7-7 7-7\"/>",
            "bag" => "<path d=\"M5 8h14l1 13H4L5 8Z\"/><path d=\"M9 8a3 3 0 0 1 6 0\"/>",
            "bell" => "<path d=\"M18 8a6 6 0 0 0-12 0c0 7-3 7-3 9h18c0-2-3-2-3-9M10 21h4\"/>",
            "calendar" => "<rect x=\"3\" y=\"5\" width=\"18\" height=\"16\" rx=\"2\"/><path d=\"M16 3v4M8 3v4M3 11h18\"/>",
            "check" => "<path d=\"m5 12 4 4L19 6\"/>",
            "check-circle" => "<circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"m8 12 3 3 5-6\"/>",
            "chevron" => "<path d=\"m9 18 6-6-6-6\"/>",
            "clock" => "<circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"M12 7v5l3 2\"/>",
            "edit" => "<path d=\"m15 5 4 4M4 20l4-.8L19 8a2.1 2.1 0 0 0-3-3L5 16l-1 4Z\"/>",
            "flag" => "<path d=\"M5 21V4m0 1c6-4 8 4 14 0v10c-6 4-8-4-14 0\"/>",
            "home" => "<path d=\"m3 10 9-7 9 7v10a1 1 0 0 1-1 1h-5v-7H9v7H4a1 1 0 0 1-1-1V10Z\"/>",
            "list" => "<path d=\"M9 6h11M9 12h11M9 18h11M4 6h.01M4 12h.01M4 18h.01\"/>",
            "login" => "<path d=\"M10 17l5-5-5-5M15 12H3M12 3h7a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2h-7\"/>",
            "map" => "<path d=\"m3 6 6-3 6 3 6-3v15l-6 3-6-3-6 3V6Z\"/><path d=\"M9 3v15M15 6v15\"/>",
            "nav" => "<path d=\"m4 4 7 17 3-7 7-3L4 4Z\"/>",
            "pause" => "<path d=\"M8 5v14M16 5v14\"/>",
            "pin" => "<path d=\"M20 10c0 5-8 12-8 12S4 15 4 10a8 8 0 1 1 16 0Z\"/><circle cx=\"12\" cy=\"10\" r=\"2.5\"/>",
            "plus" => "<circle cx=\"12\" cy=\"12\" r=\"8\"/><path d=\"M8 12h8M12 8v8\"/>",
            "radar" => "<circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"M12 3v9l6 6M5.6 5.6a9 9 0 0 0 12.8 12.8\"/>",
            "repeat" => "<path d=\"m17 2 4 4-4 4M3 11V9a3 3 0 0 1 3-3h15M7 22l-4-4 4-4m14-1v2a3 3 0 0 1-3 3H3\"/>",
            "search" => "<circle cx=\"11\" cy=\"11\" r=\"7\"/><path d=\"m20 20-4-4\"/>",
            "shield" => "<path d=\"M12 22s8-4 8-11V5l-8-3-8 3v6c0 7 8 11 8 11Z\"/>",
            "sparkles" => "<path d=\"m12 3 1.8 5.2L19 10l-5.2 1.8L12 17l-1.8-5.2L5 10l5.2-1.8L12 3ZM19 14l1.2 2.8L23 18l-2.8 1.2L19 22l-1.2-2.8L15 18l2.8-1.2L19 14ZM5 2l.8 2.2L8 5l-2.2.8L5 8l-.8-2.2L2 5l2.2-.8L5 2Z\"/>",
            "trash" => "<path d=\"M3 6h18M8 6V4h8v2m3 0-1 15H6L5 6m4 4v7m6-7v7\"/>",
            "walk" => "<circle cx=\"13\" cy=\"5\" r=\"2\"/><path d=\"m10 22 2-6-3-3 2-5 4 3 3 1M9 13l-4 4m8-1 4 2 2 4\"/>",
            "x" => "<path d=\"m18 6-12 12M6 6l12 12\"/>",
            _ => "<circle cx=\"12\" cy=\"12\" r=\"8\"/><path d=\"M8 12h8M12 8v8\"/>"
        };
        var svg = $"<svg aria-hidden=\"true\" width=\"{size}\" height=\"{size}\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\">{icon}</svg>";
        return new HtmlString(svg);
    }

    public static string CategoryIcon(string category) =>
        category switch
        {
            "Grocery" => "bag",
            "Home" => "home",
            "Gym" => "walk",
            "Work" => "calendar",
            _ => "pin"
        };
}
