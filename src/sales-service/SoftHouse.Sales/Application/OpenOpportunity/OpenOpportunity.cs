using SoftHouse.Sales.Domain;
using SoftHouse.SharedKernel;

namespace SoftHouse.Sales.Application.OpenOpportunity;

public sealed record OpenOpportunity(
    Guid OrganizationId,
    string? Title,
    Guid ClientId,
    ServiceKind? ServiceKind,
    decimal? EstimatedValue,
    Currency? Currency,
    DateOnly? PlannedStart,
    SalesActor Actor,
    Guid? ContactId = null
);
