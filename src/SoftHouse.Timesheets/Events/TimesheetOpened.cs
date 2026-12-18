using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Timesheets.Events;

/// <summary>The first hours of a person in a month. <c>Month</c> is its first day.</summary>
public sealed record TimesheetOpened(
    Guid TimesheetId,
    Guid OrganizationId,
    UserRef Person,
    DateOnly Month,
    DateTimeOffset OccurredAt
);
