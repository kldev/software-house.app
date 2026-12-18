using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Timesheets.Application.ChangeTimeEntry;

/// <param name="Month">Any day of the month the entry is in.</param>
/// <param name="Entry">The whole entry as it should be.</param>
public sealed record ChangeTimeEntry(
    Guid OrganizationId,
    UserRef Person,
    DateOnly Month,
    Guid EntryId,
    TimeEntryInput Entry
)
{
    /// <summary>Wolverine loads the stream by it.</summary>
    public Guid TimesheetId => Domain.TimesheetId.For(OrganizationId, Person.Id, Month);
}
