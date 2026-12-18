using SoftHouse.Sales.Domain;

namespace SoftHouse.Sales.Application.ChangeOpportunityStage;

/// <param name="From">The stage the caller saw. If it is no longer true, somebody was faster: a conflict.</param>
public sealed record ChangeOpportunityStage(
    Guid OpportunityId,
    Guid OrganizationId,
    OpportunityStage? From,
    OpportunityStage? To,
    SalesActor Actor
);
