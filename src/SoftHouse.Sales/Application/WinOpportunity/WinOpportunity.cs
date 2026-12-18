namespace SoftHouse.Sales.Application.WinOpportunity;

public sealed record WinOpportunity(Guid OpportunityId, Guid OrganizationId, SalesActor Actor);
