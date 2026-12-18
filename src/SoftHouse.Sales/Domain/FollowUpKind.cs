using System.ComponentModel;

namespace SoftHouse.Sales.Domain;

/// <summary>The numbers are explicit because stored events hold them: never renumber, only add.</summary>
[Description("How the salesperson will get in touch with the client.")]
public enum FollowUpKind
{
    PhoneCall = 1,
    Meeting = 2,
    Email = 3,
}
