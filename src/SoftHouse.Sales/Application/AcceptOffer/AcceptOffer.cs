namespace SoftHouse.Sales.Application.AcceptOffer;

public sealed record AcceptOffer(
    Guid OpportunityId,
    Guid OrganizationId,
    int OfferVersion,
    SalesActor Actor
);
