using Microsoft.Kiota.Abstractions;

namespace SoftHouse.Web.Common;

/// <summary>Between the day of the generated clients and that of .NET.</summary>
public static class Dates
{
    public static DateOnly ToDay(this Date date) => new(date.Year, date.Month, date.Day);

    public static Date ToDate(this DateOnly day) => new(day.Year, day.Month, day.Day);

    public static DateOnly FirstOfMonth(this DateOnly day) => new(day.Year, day.Month, 1);
}
