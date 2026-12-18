using Microsoft.Extensions.Options;

namespace SoftHouse.Web.Common;

/// <summary>
/// Between the API's instants and the times people see. The zone comes from the settings, not from the server: a
/// container runs in UTC.
/// </summary>
public sealed class AppClock(TimeProvider time, IOptions<WebSettings> settings)
{
    private readonly TimeZoneInfo _zone = TimeZoneInfo.FindSystemTimeZoneById(
        settings.Value.TimeZone
    );

    public DateTime Now => ToLocal(time.GetUtcNow());

    public DateOnly Today => DateOnly.FromDateTime(Now);

    public DateTime ToLocal(DateTimeOffset instant) =>
        TimeZoneInfo.ConvertTime(instant, _zone).DateTime;

    /// <summary>
    /// A time skipped when the clocks go forward (02:30 that night) becomes the one an hour later. One that happens
    /// twice is the second, in winter time.
    /// </summary>
    public DateTimeOffset ToInstant(DateTime local)
    {
        var picked = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (_zone.IsInvalidTime(picked))
            picked = picked.AddHours(1);
        return new DateTimeOffset(picked, _zone.GetUtcOffset(picked)).ToUniversalTime();
    }
}
