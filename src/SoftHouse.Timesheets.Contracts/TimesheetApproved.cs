using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Timesheets.Contracts;

/// <summary>
/// Every manager approved a person's month; its hours are final. It stays in the host, on a durable local queue. A month
/// is approved once, so a consumer recognizes a repeated delivery by <see cref="TimesheetId"/>.
/// </summary>
/// <param name="Month">Its first day.</param>
public sealed record TimesheetApproved(
    Guid TimesheetId,
    Guid OrganizationId,
    UserRef Person,
    DateOnly Month,
    IReadOnlyList<ApprovedHours> Lines,
    DateTimeOffset OccurredAt
);

/// <summary>The sum of one kind of work on one project.</summary>
public sealed record ApprovedHours(Guid ProjectId, WorkType WorkType, decimal Hours);
