namespace SoftHouse.Web.Components.Ui;

/// <summary>The arithmetic of the calendar: weeks from Monday, the keyboard, and the first and last day allowed.</summary>
public static class CalendarDays
{
    public static DateOnly MonthOf(DateOnly day) => new(day.Year, day.Month, 1);

    /// <summary>Whole weeks covering the month: 4 to 6 rows.</summary>
    public static IReadOnlyList<DateOnly[]> Weeks(DateOnly month)
    {
        var first = Monday(MonthOf(month));
        var last = Monday(MonthOf(month).AddMonths(1).AddDays(-1)).AddDays(6);
        return
        [
            .. Enumerable
                .Range(0, last.DayNumber - first.DayNumber + 1)
                .Select(first.AddDays)
                .Chunk(7),
        ];
    }

    /// <summary>Where a key leads from this day, or null when it is not one of the calendar's.</summary>
    public static DateOnly? Move(DateOnly day, string key) =>
        key switch
        {
            "ArrowLeft" => day.AddDays(-1),
            "ArrowRight" => day.AddDays(1),
            "ArrowUp" => day.AddDays(-7),
            "ArrowDown" => day.AddDays(7),
            "Home" => Monday(day),
            "End" => Monday(day).AddDays(6),
            "PageUp" => day.AddMonths(-1),
            "PageDown" => day.AddMonths(1),
            _ => null,
        };

    public static DateOnly Clamp(DateOnly day, DateOnly? min, DateOnly? max) =>
        day < min ? min.Value
        : day > max ? max.Value
        : day;

    private static DateOnly Monday(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
}
