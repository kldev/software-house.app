using SoftHouse.SharedKernel;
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
    /// Where the person may book hours in this month, by name: projects in progress with them on the team for at least
    /// one of its days. Somebody who joined a moment ago may not find the project here yet.
    /// </summary>
    /// <remarks><paramref name="month"/> is the first day of the month.</remarks>
    Task<IReadOnlyList<BookableProject>> ListBookableAsync(
        OrganizationId organizationId,
        Guid personId,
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
    /// One project's part of somebody's month, as of its last event. Null when it has not been sent for approval, was sent
    /// back or is being corrected: until it is sent it is the person's draft.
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

/// <param name="Periods">When the person is on the team; somebody who came back has more than one.</param>
public sealed record BookableProject(ProjectRef Project, IReadOnlyList<BookablePeriod> Periods);

/// <param name="WorkTypes">What the person may book in this time.</param>
/// <param name="To">The last day, included; null while it is open.</param>
public sealed record BookablePeriod(IReadOnlyList<WorkType> WorkTypes, DateOnly From, DateOnly? To);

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
/// <param name="Correction">When the month was approved before and is being corrected.</param>
public sealed record ProjectMonth(
    Guid TimesheetId,
    UserRef Person,
    DateOnly Month,
    TimesheetStatus Status,
    int Submission,
    ProjectApproval Approval,
    IReadOnlyList<TimeEntry> Entries,
    ProjectCorrection? Correction
);

/// <param name="ApprovedHours">What this project had before; 0 when it is new in the month.</param>
public sealed record ProjectCorrection(string Reason, decimal ApprovedHours);
