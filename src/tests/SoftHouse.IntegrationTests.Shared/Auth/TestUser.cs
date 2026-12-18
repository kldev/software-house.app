using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.IntegrationTests.Shared.Auth;

/// <summary>
/// The caller of a test request. Usually of an organization of its own, so tests sharing a database do not see each
/// other's data.
/// </summary>
public sealed record TestUser(
    Guid Id,
    string Name,
    OrganizationId OrganizationId,
    IReadOnlyList<string> Roles
)
{
    public static TestUser With(params string[] roles) =>
        new(Guid.NewGuid(), "Test User", OrganizationId.New(), roles);
}
