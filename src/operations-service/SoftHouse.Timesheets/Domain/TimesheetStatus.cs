using System.ComponentModel;

namespace SoftHouse.Timesheets.Domain;

/// <summary>The numbers are explicit because stored data may hold them: never renumber, only add.</summary>
[Description(
    "Where the month is. Its hours can be changed while Open, Rejected or Correcting. Approved means by the manager of every project in it; the person can correct it, and then it is approved again."
)]
public enum TimesheetStatus
{
    Open = 1,
    Submitted = 2,
    Approved = 3,
    Rejected = 4,
    Correcting = 5,
}
