using Marten;
using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Documents;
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

    public async Task<ClientDetails?> GetAsync(
        Guid clientId,
        OrganizationId organizationId,
        CancellationToken ct
    )
    {
        var client = await session.Events.AggregateStreamAsync<ClientProjection>(
            clientId,
            token: ct
        );
        if (client?.OrganizationId != organizationId.Value)
            return null;

        var contacts = await session
            .Query<ClientContact>()
            .Where(c => c.OrganizationId == organizationId.Value && c.ClientId == clientId)
            .OrderBy(c => c.Name)
            .ThenBy(c => c.Id)
            .ToListAsync(ct);
        return new ClientDetails(
            client.Id,
            client.Name,
            client.TaxId,
            client.Industry,
            client.RegisteredAt,
            [.. contacts.Select(c => new ContactPerson(c.Id, c.Name, c.Email, c.Phone))]
        );
    }
}
