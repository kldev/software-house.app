using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.SharedKernel.Security;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.IntegrationTests.Operations;

/// <summary>People of the demo catalogue: only they can be given a role on a project.</summary>
internal static class DemoUsers
{
    private static readonly OrganizationId Organization = OrganizationId.From(
        Guid.Parse("5d2e7c10-3b4f-4a86-9c1d-7e0f2a6b8c01")
    );

    public static readonly TestUser Pat = new(
        Guid.Parse("0f8b5a52-6c1e-4d7a-9b3e-2a1c5d7e9f04"),
        "Pat Planner",
        Organization,
        [Roles.ProjectManager]
    );

    public static readonly TestUser Dev = new(
        Guid.Parse("0f8b5a52-6c1e-4d7a-9b3e-2a1c5d7e9f05"),
        "Dev Builder",
        Organization,
        [Roles.Developer]
    );
}
