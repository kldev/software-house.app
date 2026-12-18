using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Timesheets.Application.SubmitTimesheet;

/// <param name="Month">Any day of the month.</param>
public sealed record SubmitTimesheet(Guid OrganizationId, UserRef Person, DateOnly Month)
{
    /// <summary>Wolverine loads the stream by it.</summary>
    public Guid TimesheetId => Domain.TimesheetId.For(OrganizationId, Person.Id, Month);
}
