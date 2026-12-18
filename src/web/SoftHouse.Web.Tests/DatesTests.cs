using SoftHouse.Web.Common;

namespace SoftHouse.Web.Tests;

public sealed class DatesTests
{
    [Theory]
    [InlineData(2026, 3, 2026, 3)]
    [InlineData(null, null, 2026, 12)]
    [InlineData(2026, 13, 2026, 12)]
    [InlineData(1999, 3, 2026, 12)]
    public void MonthOr_takes_the_month_of_the_address_or_the_one_of_today(
        int? year,
        int? month,
        int expectedYear,
        int expectedMonth
    ) =>
        Assert.Equal(
            new DateOnly(expectedYear, expectedMonth, 1),
            new DateOnly(2026, 12, 18).MonthOr(year, month)
        );
}
