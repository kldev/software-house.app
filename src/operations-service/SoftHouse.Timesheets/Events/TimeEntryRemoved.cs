using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Timesheets.Events;

/// <summary>Booked by mistake; its hours no longer count.</summary>
public sealed record TimeEntryRemoved(
    Guid TimesheetId,
    Guid OrganizationId,
    UserRef Person,
    Guid EntryId,
    DateTimeOffset OccurredAt
);
