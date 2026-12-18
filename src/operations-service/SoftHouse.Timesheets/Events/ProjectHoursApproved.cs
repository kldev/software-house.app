using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Timesheets.Events;

/// <summary>The manager of one project approved its part of the month.</summary>
public sealed record ProjectHoursApproved(
    Guid TimesheetId,
    Guid OrganizationId,
    UserRef Person,
    int Submission,
    ProjectRef Project,
    UserRef ApprovedBy,
    DateTimeOffset OccurredAt
);
