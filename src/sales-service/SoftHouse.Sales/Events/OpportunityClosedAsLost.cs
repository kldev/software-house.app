using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Sales.Events;

/// <summary>The client did not buy. A new chance with the same client is a new opportunity.</summary>
public sealed record OpportunityClosedAsLost(
    Guid OpportunityId,
    Guid OrganizationId,
    string Reason,
    UserRef ClosedBy,
    DateTimeOffset OccurredAt
);
