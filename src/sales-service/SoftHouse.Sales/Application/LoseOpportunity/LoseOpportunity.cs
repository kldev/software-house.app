namespace SoftHouse.Sales.Application.LoseOpportunity;

public sealed record LoseOpportunity(
    Guid OpportunityId,
    Guid OrganizationId,
    string? Reason,
    SalesActor Actor
);
