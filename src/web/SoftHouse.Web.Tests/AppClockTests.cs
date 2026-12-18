using System.Globalization;
using Microsoft.Extensions.Options;
using SoftHouse.Web.Common;

namespace SoftHouse.Web.Tests;

public sealed class AppClockTests
{
    private readonly AppClock _clock = new(
        TimeProvider.System,
        Options.Create(new WebSettings { TimeZone = "Europe/Warsaw" })
    );

    [Theory]
    [InlineData("2026-12-18T10:00", "2026-12-18T09:00Z")]
    [InlineData("2026-07-01T10:00", "2026-07-01T08:00Z")]
    public void ToInstant_uses_the_offset_of_that_day(string local, string instant) =>
        Assert.Equal(
            DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture),
            _clock.ToInstant(DateTime.Parse(local, CultureInfo.InvariantCulture))
        );

    [Fact]
    public void ToInstant_moves_a_time_that_the_clock_change_skips_an_hour_later() =>
        Assert.Equal(
            DateTimeOffset.Parse("2026-03-29T01:30Z", CultureInfo.InvariantCulture),
            _clock.ToInstant(new DateTime(2026, 3, 29, 2, 30, 0))
        );

    [Fact]
    public void ToInstant_takes_winter_time_when_a_time_happens_twice() =>
        Assert.Equal(
            DateTimeOffset.Parse("2026-10-25T01:30Z", CultureInfo.InvariantCulture),
            _clock.ToInstant(new DateTime(2026, 10, 25, 2, 30, 0))
        );

    [Fact]
    public void ToLocal_is_the_way_back()
    {
        var picked = new DateTime(2026, 12, 18, 14, 45, 0);

        Assert.Equal(picked, _clock.ToLocal(_clock.ToInstant(picked)));
    }
}
