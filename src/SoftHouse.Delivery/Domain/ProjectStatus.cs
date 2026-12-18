using System.ComponentModel;

namespace SoftHouse.Delivery.Domain;

/// <summary>The numbers are explicit because stored data may hold them: never renumber, only add.</summary>
[Description("Where the project is in its life. Planned: sold, the work has not started.")]
public enum ProjectStatus
{
    Planned = 1,
}
