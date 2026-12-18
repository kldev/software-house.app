using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Paging;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.Timesheets.Domain;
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

    /// <summary>
    /// Months with hours on projects this person runs, waiting for their decision, the longest waiting first. A change
    /// made a moment ago may not be there yet.
    /// </summary>
    Task<Slice<TimesheetToApprove>> ListToApproveAsync(
        OrganizationId organizationId,
        Guid managerId,
        PageRequest page,
        CancellationToken ct
    );

    /// <summary>
    /// One project's part of somebody's month, as of its last event. Null when it has not been sent for approval, or was
    /// sent back: until then it is the person's draft.
    /// </summary>
    /// <exception cref="NotFoundException">There is no such project in this organization.</exception>
    /// <exception cref="ForbiddenException">Somebody else runs the project.</exception>
    Task<ProjectMonth?> GetProjectMonthAsync(
        Guid timesheetId,
        Guid projectId,
        OrganizationId organizationId,
        Guid managerId,
        CancellationToken ct
    );
}

/// <param name="Projects">Only those the asking manager runs and has not decided about.</param>
public sealed record TimesheetToApprove(
    Guid TimesheetId,
    UserRef Person,
    DateOnly Month,
    int Submission,
    DateTimeOffset SubmittedAt,
    IReadOnlyList<ProjectHours> Projects
);

/// <param name="Submission">To send back with the decision.</param>
public sealed record ProjectMonth(
    Guid TimesheetId,
    UserRef Person,
    DateOnly Month,
    TimesheetStatus Status,
    int Submission,
    ProjectApproval Approval,
    IReadOnlyList<TimeEntry> Entries
);
