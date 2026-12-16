namespace MemoPulse.Helpers;

public static class DayMask
{
    public static int Bit(DayOfWeek day) => 1 << ((int)day + 6) % 7;

    public static int FromDays(IEnumerable<int> days)
    {
        var mask = 0;
        foreach (var day in days)
            if (day is >= 0 and <= 6)
                mask |= 1 << day;
        return mask;
    }

    public static string FullLabel(int mask)
    {
        var names = new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
        var picked = Enumerable.Range(0, 7).Where(i => (mask & (1 << i)) != 0).Select(i => names[i]).ToList();
        return picked.Count == 0 ? "Doesn't repeat"
            : picked.Count == 7 ? "Every day"
            : "Every " + string.Join(", ", picked);
    }
}
