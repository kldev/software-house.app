using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Timesheets.Events;

/// <summary>
/// The manager of one project sent the month back. The person may change all of it, so approvals given in this submission
/// no longer count.
/// </summary>
public sealed record TimesheetRejected(
    Guid TimesheetId,
    Guid OrganizationId,
    UserRef Person,
    int Submission,
    ProjectRef Project,
    string Reason,
    UserRef RejectedBy,
    DateTimeOffset OccurredAt
);
