using SoftHouse.SharedKernel.Security;
using SoftHouse.Web.Common;

namespace SoftHouse.IntegrationTests.Login;

/// <summary>The web does not reference the kernel, so its list of roles is its own. No containers.</summary>
public sealed class RolesTests
{
    [Fact]
    public void An_administrator_can_give_every_role_the_hosts_know() =>
        Assert.Equal(Roles.All.Order(), Person.KnownRoles.Select(known => known.Role).Order());
}
