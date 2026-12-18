using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.Timesheets.Domain;

namespace SoftHouse.Timesheets.Events;

/// <summary>The whole entry as it is now, under the same id.</summary>
public sealed record TimeEntryChanged(
    Guid TimesheetId,
    Guid OrganizationId,
    UserRef Person,
    TimeEntry Entry,
    DateTimeOffset OccurredAt
);
