using SoftHouse.SharedKernel.Time;

namespace SoftHouse.Sales.Domain.Tests.SharedKernel;

public sealed class FixedClockTests
{
    [Fact]
    public void The_chosen_moment_is_read_back_in_utc()
    {
        var clock = new FixedClock(new DateTimeOffset(2026, 3, 1, 1, 0, 0, TimeSpan.FromHours(2)));

        Assert.Equal(new DateTimeOffset(2026, 2, 28, 23, 0, 0, TimeSpan.Zero), clock.UtcNow);
        Assert.Equal(TimeSpan.Zero, clock.UtcNow.Offset);
    }
}
