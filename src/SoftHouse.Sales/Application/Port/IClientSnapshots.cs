using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Application.Port;

public interface IClientSnapshots
{
    /// <summary>
    /// The client as of its last event, or null when it is not this organization's - "not there", never "forbidden".
    /// </summary>
    Task<ClientSnapshot?> GetClientAsync(
        Guid clientId,
        OrganizationId organizationId,
        CancellationToken ct
    );
}
