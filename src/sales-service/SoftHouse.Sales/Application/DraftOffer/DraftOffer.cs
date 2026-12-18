using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.SharedKernel;

namespace SoftHouse.Sales.Application.DraftOffer;

/// <param name="PreviousVersion">
/// The latest version the caller saw, 0 when there was none. If it is no longer true, somebody was faster: a conflict.
/// </param>
public sealed record DraftOffer(
    Guid OpportunityId,
    Guid OrganizationId,
    int? PreviousVersion,
    PricingModel? PricingModel,
    IReadOnlyList<OfferLineInput?>? Lines,
    decimal? FixedAmount,
    Currency? Currency,
    SalesActor Actor
);
