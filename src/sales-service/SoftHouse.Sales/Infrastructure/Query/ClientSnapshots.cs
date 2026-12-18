using Marten;
using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Domain;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Infrastructure.Query;

/// <summary>
/// From the client's stream, not the projection: an opportunity is often opened right after its client was registered,
/// before the daemon caught up, and the stream is only a few events long. Public because Wolverine's generated code, in
/// another assembly, creates it.
/// </summary>
public sealed class ClientSnapshots(IDocumentSession session) : IClientSnapshots
{
    public async Task<ClientSnapshot?> GetClientAsync(
        Guid clientId,
        OrganizationId organizationId,
        CancellationToken ct
    )
    {
        var client = await session.Events.AggregateStreamAsync<Client>(clientId, token: ct);
        return client is not null && client.OrganizationId == organizationId
            ? new ClientSnapshot(client.Id, client.Name.Value, client.TaxId?.Value)
            : null;
    }
}
