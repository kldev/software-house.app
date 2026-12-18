using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.Timesheets.Domain;

namespace SoftHouse.Timesheets.Events;

/// <summary>The person booked hours of their own.</summary>
public sealed record TimeEntryLogged(
    Guid TimesheetId,
    Guid OrganizationId,
    UserRef Person,
    TimeEntry Entry,
    DateTimeOffset OccurredAt
);
