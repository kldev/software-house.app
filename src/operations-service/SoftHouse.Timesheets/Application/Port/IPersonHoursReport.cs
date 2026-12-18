using SoftHouse.SharedKernel.Paging;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.Timesheets.Domain;

namespace SoftHouse.Timesheets.Application.Port;

public interface IPersonHoursReport
{
    /// <summary>
    /// Everybody in the organization who booked hours in the month (given by its first day), by name. A change made a
    /// moment ago may not be there yet.
    /// </summary>
    Task<Slice<PersonHoursItem>> ListAsync(
        OrganizationId organizationId,
        DateOnly month,
        PageRequest page,
        CancellationToken ct
    );
}

/// <param name="BookedHours">What the person has in the month now, approved or not.</param>
/// <param name="ApprovedHours">As of the last approval of the whole month; these count in the budgets.</param>
/// <param name="Projects">By name.</param>
public sealed record PersonHoursItem(
    Guid PersonId,
    string PersonName,
    TimesheetStatus Status,
    decimal BookedHours,
    decimal ApprovedHours,
    IReadOnlyList<PersonHoursProject> Projects
);

/// <param name="BookedHours">0 when a correction took away all the approved hours.</param>
public sealed record PersonHoursProject(
    Guid ProjectId,
    string ProjectName,
    string ClientName,
    decimal BookedHours,
    decimal ApprovedHours
);
