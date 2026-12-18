namespace SoftHouse.Sales.Application.ChooseOpportunityContact;

/// <param name="ContactId">Null for nobody.</param>
public sealed record ChooseOpportunityContact(
    Guid OpportunityId,
    Guid OrganizationId,
    Guid? ContactId,
    SalesActor Actor
);
