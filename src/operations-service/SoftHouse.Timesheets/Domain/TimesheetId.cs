using System.Globalization;
using SoftHouse.SharedKernel.Identifiers;

namespace SoftHouse.Timesheets.Domain;

/// <summary>
/// The id of a person's month, computed from the two: the first entry needs no lookup, and two first entries at the
/// same moment cannot open two timesheets.
/// </summary>
public static class TimesheetId
{
    /// <summary><paramref name="day"/> is any day of the month.</summary>
    public static Guid For(Guid organizationId, Guid personId, DateOnly day) =>
        NamedGuid.From(
            string.Create(
                CultureInfo.InvariantCulture,
                $"{organizationId:N}/{personId:N}/{day:yyyy-MM}"
            )
        );
}
