using System.Globalization;
using SoftHouse.Web.Components.Ui;

namespace SoftHouse.Web.Tests;

public sealed class CalendarDaysTests
{
    [Theory]
    [InlineData("2027-02-01", 4, "2027-02-01", "2027-02-28")]
    [InlineData("2026-12-18", 5, "2026-11-30", "2027-01-03")]
    [InlineData("2026-08-01", 6, "2026-07-27", "2026-09-06")]
    public void Weeks_are_whole_and_cover_the_month(
        string day,
        int weeks,
        string first,
        string last
    )
    {
        var result = CalendarDays.Weeks(DateOnly.Parse(day, CultureInfo.InvariantCulture));

        Assert.Equal(weeks, result.Count);
        Assert.All(result, week => Assert.Equal(7, week.Length));
        Assert.Equal(DateOnly.Parse(first, CultureInfo.InvariantCulture), result[0][0]);
        Assert.Equal(DateOnly.Parse(last, CultureInfo.InvariantCulture), result[^1][^1]);
    }

    [Theory]
    [InlineData("ArrowLeft", "2026-12-30")]
    [InlineData("ArrowRight", "2027-01-01")]
    [InlineData("ArrowUp", "2026-12-24")]
    [InlineData("ArrowDown", "2027-01-07")]
    [InlineData("Home", "2026-12-28")]
    [InlineData("End", "2027-01-03")]
    [InlineData("PageUp", "2026-11-30")]
    [InlineData("PageDown", "2027-01-31")]
    public void Move_follows_the_key(string key, string expected) =>
        Assert.Equal(
            DateOnly.Parse(expected, CultureInfo.InvariantCulture),
            CalendarDays.Move(new DateOnly(2026, 12, 31), key)
        );

    [Fact]
    public void Move_leaves_other_keys_alone() =>
        Assert.Null(CalendarDays.Move(new DateOnly(2026, 12, 31), "Tab"));

    [Fact]
    public void Clamp_keeps_the_day_between_the_first_and_the_last_allowed()
    {
        var min = new DateOnly(2026, 12, 10);
        var max = new DateOnly(2026, 12, 20);

        Assert.Equal(min, CalendarDays.Clamp(new DateOnly(2026, 12, 1), min, max));
        Assert.Equal(max, CalendarDays.Clamp(new DateOnly(2026, 12, 31), min, max));
        Assert.Equal(
            new DateOnly(2026, 12, 31),
            CalendarDays.Clamp(new DateOnly(2026, 12, 31), null, null)
        );
    }
}
