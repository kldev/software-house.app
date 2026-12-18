namespace SoftHouse.Sales.Application.CompleteFollowUp;

public sealed record CompleteFollowUp(
    Guid OpportunityId,
    Guid OrganizationId,
    Guid FollowUpId,
    SalesActor Actor
);
