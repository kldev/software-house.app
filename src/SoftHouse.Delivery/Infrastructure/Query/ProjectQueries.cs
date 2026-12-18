using Marten;
using SoftHouse.Delivery.Application.Port;
using SoftHouse.Delivery.Projections;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Delivery.Infrastructure.Query;

internal sealed class ProjectQueries(IQuerySession session) : IProjectQueries
{
    public async Task<ProjectDetails?> GetAsync(
        Guid projectId,
        OrganizationId organizationId,
        CancellationToken ct
    )
    {
        var details = await session.Events.AggregateStreamAsync<ProjectDetails>(
            projectId,
            token: ct
        );
        return details?.OrganizationId == organizationId.Value ? details : null;
    }
}
