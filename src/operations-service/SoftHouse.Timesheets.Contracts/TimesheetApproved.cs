using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Timesheets.Contracts;

/// <summary>
/// Every manager approved a person's month. It stays in the host, on a durable local queue. A corrected month is approved
/// again, so a consumer recognizes a repeated delivery by <see cref="TimesheetId"/> and <see cref="Submission"/>.
/// </summary>
/// <param name="Submission">Which sending of the month was approved.</param>
/// <param name="Month">Its first day.</param>
/// <param name="Lines">
/// What changed since the last approval: the first time all the hours, after a correction only the difference. Differences
/// add up to the same in any order.
/// </param>
public sealed record TimesheetApproved(
    Guid TimesheetId,
    int Submission,
    Guid OrganizationId,
    UserRef Person,
    DateOnly Month,
    IReadOnlyList<ApprovedHours> Lines,
    DateTimeOffset OccurredAt
);

/// <summary>The sum of one kind of work on one project; negative when a correction took hours away.</summary>
public sealed record ApprovedHours(Guid ProjectId, WorkType WorkType, decimal Hours);
