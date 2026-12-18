using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Timesheets.Events;

/// <summary>The last project was approved: its hours now count in the budgets.</summary>
public sealed record TimesheetFullyApproved(
    Guid TimesheetId,
    Guid OrganizationId,
    UserRef Person,
    int Submission,
    DateTimeOffset OccurredAt
);
