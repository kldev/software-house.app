using SoftHouse.Sales.Domain;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Sales.Events;

/// <summary>A company became a client of the organization: opportunities can be opened for it.</summary>
public sealed record ClientRegistered(
    Guid ClientId,
    Guid OrganizationId,
    string Name,
    string? TaxId,
    Industry? Industry,
    UserRef RegisteredBy,
    DateTimeOffset OccurredAt
);
