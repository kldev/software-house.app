using SoftHouse.Sales.Domain;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Sales.Events;

/// <summary>A new version of the opportunity's offer. It replaces the previous one, which stays readable.</summary>
/// <param name="Version">1, 2, 3... within the opportunity.</param>
/// <param name="FixedAmount">Only in a fixed price.</param>
/// <param name="Total">What the client would pay, counted when the version was drafted.</param>
public sealed record OfferDrafted(
    Guid OpportunityId,
    Guid OrganizationId,
    int Version,
    PricingModel PricingModel,
    IReadOnlyList<OfferLine> Lines,
    decimal? FixedAmount,
    Currency Currency,
    decimal Total,
    UserRef DraftedBy,
    DateTimeOffset OccurredAt
);
