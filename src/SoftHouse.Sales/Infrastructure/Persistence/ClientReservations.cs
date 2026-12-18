using Marten;
using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Documents;
using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Infrastructure.Persistence;

/// <summary>Public because Wolverine's generated code, in another assembly, creates it.</summary>
public sealed class ClientReservations(IDocumentSession session) : IClientReservations
{
    public async Task<TakenClientKeys> FindTakenAsync(
        OrganizationId organizationId,
        ClientName name,
        TaxId? taxId,
        CancellationToken ct
    ) =>
        new(
            await IsTakenAsync(organizationId, ClientReservationKind.Name, name.UniqueKey, ct),
            taxId is not null
                && await IsTakenAsync(organizationId, ClientReservationKind.TaxId, taxId.Value, ct)
        );

    public void Reserve(
        OrganizationId organizationId,
        ClientId clientId,
        ClientName name,
        TaxId? taxId
    )
    {
        Insert(ClientReservationKind.Name, name.UniqueKey);
        if (taxId is not null)
            Insert(ClientReservationKind.TaxId, taxId.Value);
        return;

        void Insert(ClientReservationKind kind, string key) =>
            session.Insert(
                new ClientReservation(
                    Guid.CreateVersion7(),
                    organizationId.Value,
                    kind,
                    key,
                    clientId.Value
                )
            );
    }

    private Task<bool> IsTakenAsync(
        OrganizationId organizationId,
        ClientReservationKind kind,
        string key,
        CancellationToken ct
    ) =>
        session
            .Query<ClientReservation>()
            .AnyAsync(
                r => r.OrganizationId == organizationId.Value && r.Kind == kind && r.Key == key,
                ct
            );
}
