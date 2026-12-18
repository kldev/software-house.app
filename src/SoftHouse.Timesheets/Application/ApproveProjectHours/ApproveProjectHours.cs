namespace SoftHouse.Timesheets.Application.ApproveProjectHours;

public sealed record ApproveProjectHours(Decision Decision)
{
    /// <summary>Wolverine loads the stream by it.</summary>
    public Guid TimesheetId => Decision.TimesheetId;
}
