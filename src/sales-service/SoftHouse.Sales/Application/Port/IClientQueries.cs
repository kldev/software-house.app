using SoftHouse.Sales.Domain;
using SoftHouse.SharedKernel.Paging;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Application.Port;

public interface IClientQueries
{
    /// <summary>The organization's clients by name. A client registered a moment ago may not be there yet.</summary>
    Task<Slice<ClientListItem>> ListAsync(
        OrganizationId organizationId,
        PageRequest page,
        CancellationToken ct
    );

    /// <summary>The client as of its last event, or null when it is not this organization's.</summary>
    Task<ClientDetails?> GetAsync(
        Guid clientId,
        OrganizationId organizationId,
        CancellationToken ct
    );
}

public sealed record ClientListItem(
    Guid Id,
    string Name,
    string? TaxId,
    Industry? Industry,
    DateTimeOffset RegisteredAt
);
