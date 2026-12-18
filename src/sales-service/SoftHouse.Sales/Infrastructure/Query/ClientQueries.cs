using Marten;
using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Projections;
using SoftHouse.SharedKernel.Paging;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Infrastructure.Query;

internal sealed class ClientQueries(IQuerySession session) : IClientQueries
{
    public async Task<Slice<ClientListItem>> ListAsync(
        OrganizationId organizationId,
        PageRequest page,
        CancellationToken ct
    )
    {
        var rows = await session
            .Query<ClientProjection>()
            .Where(c => c.OrganizationId == organizationId.Value)
            .OrderBy(c => c.Name)
            .ThenBy(c => c.Id)
            .Skip(page.Skip)
            .Take(page.Take)
            .ToListAsync(ct);

        return page.ToSlice<ClientListItem>([
            .. rows.Select(c => new ClientListItem(
                c.Id,
                c.Name,
                c.TaxId,
                c.Industry,
                c.RegisteredAt
            )),
        ]);
    }
}
