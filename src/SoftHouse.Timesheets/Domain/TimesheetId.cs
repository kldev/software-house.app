using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SoftHouse.Timesheets.Domain;

/// <summary>
/// The id of a person's month, computed from the two: the first entry needs no lookup, and two first entries at the
/// same moment cannot open two timesheets.
/// </summary>
public static class TimesheetId
{
    /// <summary><paramref name="day"/> is any day of the month.</summary>
    public static Guid For(Guid organizationId, Guid personId, DateOnly day)
    {
        var name = string.Create(
            CultureInfo.InvariantCulture,
            $"{organizationId:N}/{personId:N}/{day:yyyy-MM}"
        );
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(name)).AsSpan(0, 16);
        // Version 8 of RFC 9562: "made by the application's own rule".
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x80);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes, bigEndian: true);
    }
}
