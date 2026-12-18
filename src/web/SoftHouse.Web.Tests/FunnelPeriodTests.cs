using System.Globalization;
using SoftHouse.Web.Features.Opportunities;

namespace SoftHouse.Web.Tests;

public sealed class FunnelPeriodTests
{
    [Theory]
    [InlineData(FunnelPeriod.ThisQuarter, "2026-01-01", "2026-01-01")]
    [InlineData(FunnelPeriod.ThisQuarter, "2026-06-30", "2026-04-01")]
    [InlineData(FunnelPeriod.ThisQuarter, "2026-12-18", "2026-10-01")]
    [InlineData(FunnelPeriod.ThisYear, "2026-12-18", "2026-01-01")]
    public void FirstDay_is_the_first_of_the_quarter_or_the_year(
        FunnelPeriod period,
        string today,
        string expected
    ) => Assert.Equal(Day(expected), period.FirstDay(Day(today)));

    private static DateOnly Day(string day) => DateOnly.Parse(day, CultureInfo.InvariantCulture);
}
