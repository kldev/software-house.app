using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Sales.Events;

/// <summary>The client agreed to this version; no other can follow.</summary>
/// <param name="AcceptedBy">Who recorded it in the system.</param>
public sealed record OfferAccepted(
    Guid OpportunityId,
    Guid OrganizationId,
    int Version,
    UserRef AcceptedBy,
    DateTimeOffset OccurredAt
);
