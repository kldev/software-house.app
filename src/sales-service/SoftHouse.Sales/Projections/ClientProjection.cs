using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Events;

namespace SoftHouse.Sales.Projections;

/// <summary>A client as the list shows it, kept by the async daemon.</summary>
public sealed record ClientProjection(
    Guid Id,
    Guid OrganizationId,
    string Name,
    string? TaxId,
    Industry? Industry,
    DateTimeOffset RegisteredAt
)
{
    public static ClientProjection Create(ClientRegistered @event) =>
        new(
            @event.ClientId,
            @event.OrganizationId,
            @event.Name,
            @event.TaxId,
            @event.Industry,
            @event.OccurredAt
        );
}
