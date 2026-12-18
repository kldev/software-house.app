using SoftHouse.SharedKernel.Time;

namespace SoftHouse.Seed;

/// <summary>
/// The real time, except for what the seed is doing at a moment of its story. The moment belongs to the calling flow
/// alone: a handler the seed invokes sees it, every other request sees the real time.
/// </summary>
public sealed class SeedClock : IClock
{
    private static readonly AsyncLocal<DateTimeOffset?> Moment = new();

    public DateTimeOffset UtcNow => Moment.Value ?? DateTimeOffset.UtcNow;

    /// <summary>Until disposed, everything this flow invokes happens at this moment.</summary>
    public static IDisposable At(DateTimeOffset moment)
    {
        var previous = Moment.Value;
        Moment.Value = moment.ToUniversalTime();
        return new Restore(previous);
    }

    private sealed class Restore(DateTimeOffset? previous) : IDisposable
    {
        public void Dispose() => Moment.Value = previous;
    }
}
