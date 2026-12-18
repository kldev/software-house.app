using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.Timesheets.Projections;

namespace SoftHouse.Timesheets.Application.Port;

public interface ITimesheetQueries
{
    /// <summary>The person's month as of its last event; an empty one when they have not booked anything in it.</summary>
    /// <remarks><paramref name="month"/> is the first day of the month.</remarks>
    Task<TimesheetDetails> GetAsync(
        OrganizationId organizationId,
        UserRef person,
        DateOnly month,
        CancellationToken ct
    );
}
