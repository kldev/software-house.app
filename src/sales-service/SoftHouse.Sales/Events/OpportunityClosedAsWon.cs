using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Sales.Events;

/// <summary>
/// The sale is made. The other host hears about it from the contract <c>OpportunityWon</c>, never from this event.
/// </summary>
public sealed record OpportunityClosedAsWon(
    Guid OpportunityId,
    Guid OrganizationId,
    int AcceptedOfferVersion,
    UserRef ClosedBy,
    DateTimeOffset OccurredAt
);
