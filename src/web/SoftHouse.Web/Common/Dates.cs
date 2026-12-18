using Microsoft.Kiota.Abstractions;

namespace SoftHouse.Web.Common;

/// <summary>Between the day of the generated clients and that of .NET.</summary>
public static class Dates
{
    public static DateOnly ToDay(this Date date) => new(date.Year, date.Month, date.Day);

    public static Date ToDate(this DateOnly day) => new(day.Year, day.Month, day.Day);

    public static DateOnly FirstOfMonth(this DateOnly day) => new(day.Year, day.Month, 1);

    /// <summary>The month of an address, by its first day. Anything that is not a month is the one of today.</summary>
    public static DateOnly MonthOr(this DateOnly today, int? year, int? month) =>
        year is >= 2000 and <= 2100 && month is >= 1 and <= 12
            ? new DateOnly(year.Value, month.Value, 1)
            : today.FirstOfMonth();
}
