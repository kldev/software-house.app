using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Timesheets.Events;

/// <summary>The last project was approved: the month is final.</summary>
public sealed record TimesheetFullyApproved(
    Guid TimesheetId,
    Guid OrganizationId,
    UserRef Person,
    int Submission,
    DateTimeOffset OccurredAt
);
