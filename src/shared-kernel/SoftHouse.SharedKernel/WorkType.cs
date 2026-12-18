using System.ComponentModel;

namespace SoftHouse.SharedKernel;

/// <summary>
/// The kinds of work every module speaks of: an offer prices them, a project budgets them, a timesheet books hours on
/// them. The numbers are explicit because stored data may hold them: never renumber, only add.
/// </summary>
[Description("Kind of work hours are offered, budgeted and booked in.")]
public enum WorkType
{
    Analysis = 1,
    Design = 2,
    Development = 3,
    Testing = 4,
    DevOps = 5,
    ProjectManagement = 6,
    Consulting = 7,
    Support = 8,
}
