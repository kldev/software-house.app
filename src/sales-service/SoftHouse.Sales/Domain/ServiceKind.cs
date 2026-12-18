using System.ComponentModel;

namespace SoftHouse.Sales.Domain;

/// <summary>The numbers are explicit because stored events hold them: never renumber, only add.</summary>
[Description("What the client would buy.")]
public enum ServiceKind
{
    WebApplication = 1,
    MobileApplication = 2,
    Maintenance = 3,
    Consulting = 4,
    DedicatedTeam = 5,
}
