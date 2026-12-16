namespace MemoPulse.Helpers;

public static class Fmt
{
    public static string Hm(TimeSpan? value) =>
        value.HasValue ? $"{value.Value.Hours:00}:{value.Value.Minutes:00}" : "";

    public static string Time(TimeSpan value) =>
        DateTime.Today.Add(value).ToString("h:mm tt");

    public static string Clock(DateTime value) => value.ToString("h:mm tt");

    public static string Window(TimeSpan start, TimeSpan end) =>
        $"{Time(start)} to {Time(end)}";

    public static string Relative(TimeSpan target, DateTime now)
    {
        var targetTime = now.Date.Add(target);
        var diff = targetTime - now;
        return diff.TotalMinutes >= 0
            ? $"In {(int)Math.Ceiling(diff.TotalMinutes)} min"
            : "Passed today";
    }

    public static string Ago(DateTime value, DateTime now)
    {
        var minutes = Math.Max(0, (int)(now - value).TotalMinutes);
        return minutes < 1 ? "Just now"
            : minutes < 60 ? $"{minutes} min ago"
            : minutes < 1440 ? $"{minutes / 60} hr ago"
            : $"{minutes / 1440} day ago";
    }
}
