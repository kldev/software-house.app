using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Sales.Application.Port;

/// <summary>The names and tax IDs an organization's clients already use. Each is used once.</summary>
public interface IClientReservations
{
    /// <summary>Which of the two another client already has, for a readable refusal.</summary>
    Task<TakenClientKeys> FindTakenAsync(
        OrganizationId organizationId,
        ClientName name,
        TaxId? taxId,
        CancellationToken ct
    );

    /// <summary>Claims both in the handler's transaction; a unique index refuses a key claimed meanwhile.</summary>
    void Reserve(OrganizationId organizationId, ClientId clientId, ClientName name, TaxId? taxId);
}

public sealed record TakenClientKeys(bool Name, bool TaxId);
