using SoftHouse.SharedKernel.Security;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Sales.Application;

/// <summary>Who is calling and whether they manage sales, from the token. The endpoint puts it into the command.</summary>
public sealed record SalesActor(UserRef User, bool IsManager)
{
    public static SalesActor From(UserRef user, IEnumerable<string> roles) =>
        new(user, roles.Contains(Roles.SalesManager));
}
