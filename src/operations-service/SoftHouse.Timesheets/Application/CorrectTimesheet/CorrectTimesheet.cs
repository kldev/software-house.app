using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Timesheets.Application.CorrectTimesheet;

/// <param name="Month">Any day of the month.</param>
public sealed record CorrectTimesheet(
    Guid OrganizationId,
    UserRef Person,
    DateOnly Month,
    string? Reason
)
{
    /// <summary>Wolverine loads the stream by it.</summary>
    public Guid TimesheetId => Domain.TimesheetId.For(OrganizationId, Person.Id, Month);
}
