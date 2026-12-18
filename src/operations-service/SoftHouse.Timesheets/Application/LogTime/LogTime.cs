using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Timesheets.Application.LogTime;

public sealed record LogTime(Guid OrganizationId, UserRef Person, TimeEntryInput Entry)
{
    /// <summary>Wolverine loads the stream by it. Without a day it finds nothing, and the handler refuses.</summary>
    public Guid TimesheetId =>
        Domain.TimesheetId.For(OrganizationId, Person.Id, Entry.Day.GetValueOrDefault());
}
