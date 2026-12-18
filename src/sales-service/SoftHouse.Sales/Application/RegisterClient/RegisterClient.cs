using SoftHouse.Sales.Domain;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Sales.Application.RegisterClient;

public sealed record RegisterClient(
    Guid OrganizationId,
    string? Name,
    string? TaxId,
    Industry? Industry,
    UserRef RegisteredBy
);
