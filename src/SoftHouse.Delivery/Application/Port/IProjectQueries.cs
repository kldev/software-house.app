using SoftHouse.Delivery.Projections;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Delivery.Application.Port;

public interface IProjectQueries
{
    /// <summary>The project as of its last event, or null when it is not this organization's.</summary>
    Task<ProjectDetails?> GetAsync(
        Guid projectId,
        OrganizationId organizationId,
        CancellationToken ct
    );
}
