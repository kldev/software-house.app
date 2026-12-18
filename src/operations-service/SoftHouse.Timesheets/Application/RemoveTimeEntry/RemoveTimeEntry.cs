using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Timesheets.Application.RemoveTimeEntry;

/// <param name="Month">Any day of the month the entry is in.</param>
public sealed record RemoveTimeEntry(
    Guid OrganizationId,
    UserRef Person,
    DateOnly Month,
    Guid EntryId
)
{
    /// <summary>Wolverine loads the stream by it.</summary>
    public Guid TimesheetId => Domain.TimesheetId.For(OrganizationId, Person.Id, Month);
}
