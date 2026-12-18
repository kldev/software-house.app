using SoftHouse.People.Documents;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.People.Application.Port;

/// <summary>People as their administrator sees them. Other modules read them through IUserSnapshotRepository.</summary>
public interface IPeopleQueries
{
    /// <summary>Null when they are not in this organization.</summary>
    Task<Person?> GetAsync(Guid personId, OrganizationId organizationId, CancellationToken ct);

    /// <summary>Everybody in this organization, by name.</summary>
    Task<IReadOnlyList<Person>> ListAsync(OrganizationId organizationId, CancellationToken ct);
}
