namespace SoftHouse.SharedKernel.Time;

/// <summary>A clock that stands still, for tests and for demo data with chosen dates.</summary>
public sealed class FixedClock(DateTimeOffset now) : IClock
{
    public DateTimeOffset UtcNow { get; } = now.ToUniversalTime();
}
