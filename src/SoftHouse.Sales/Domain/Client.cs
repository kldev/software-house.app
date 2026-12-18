using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Domain;

/// <summary>A company the software house sells to. Rebuilt from its stream, never stored as a document.</summary>
// ReSharper disable once ClassCannotBeInstantiated - Marten creates it when it replays the stream
public sealed class Client : IOrganizationDomain
{
    private Client() { }

    // ReSharper disable once UnusedAutoPropertyAccessor.Global - the stream's id
    public Guid Id { get; private set; }

    public OrganizationId OrganizationId { get; private set; }

    public ClientName Name { get; private set; } = null!;

    public TaxId? TaxId { get; private set; }

    public Industry? Industry { get; private set; }

    public void Apply(ClientRegistered @event)
    {
        Id = @event.ClientId;
        OrganizationId = OrganizationId.From(@event.OrganizationId);
        Name = ClientName.Create(@event.Name);
        TaxId = @event.TaxId is null ? null : TaxId.Create(@event.TaxId);
        Industry = @event.Industry;
    }
}
