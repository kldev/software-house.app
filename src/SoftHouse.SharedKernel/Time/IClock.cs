namespace SoftHouse.SharedKernel.Time;

/// <summary>The only source of time for handlers: an event's time is then a value a test can choose.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
