namespace SoftHouse.Timesheets.Application.RejectTimesheet;

public sealed record RejectTimesheet(Decision Decision, string? Reason)
{
    /// <summary>Wolverine loads the stream by it.</summary>
    public Guid TimesheetId => Decision.TimesheetId;
}
