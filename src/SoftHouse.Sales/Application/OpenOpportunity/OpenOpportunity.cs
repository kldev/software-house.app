using SoftHouse.Sales.Domain;

namespace SoftHouse.Sales.Application.OpenOpportunity;

public sealed record OpenOpportunity(
    Guid OrganizationId,
    string? Title,
    Guid ClientId,
    ServiceKind? ServiceKind,
    decimal? EstimatedValue,
    string? Currency,
    DateOnly? PlannedStart,
    SalesActor Actor
);
