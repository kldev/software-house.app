using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Timesheets.Events;

/// <summary>
/// The person opened their approved month again. The approved hours stay in the budgets until the corrected ones are
/// approved.
/// </summary>
public sealed record TimesheetCorrectionStarted(
    Guid TimesheetId,
    Guid OrganizationId,
    UserRef Person,
    string Reason,
    DateTimeOffset OccurredAt
);
