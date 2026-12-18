using SoftHouse.Delivery.Domain;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Events;

/// <summary>Something was sold and is to be delivered. Nobody here planned it: it follows from the sale.</summary>
/// <param name="OpportunityId">The sale it comes from, in Sales.</param>
/// <param name="Salesperson">Who sold it.</param>
/// <param name="FixedAmount">Only in a fixed price.</param>
/// <param name="Value">What the client pays by the accepted offer.</param>
/// <param name="OccurredAt">When it was sold, however late the message came.</param>
public sealed record ProjectPlanned(
    Guid ProjectId,
    Guid OrganizationId,
    Guid OpportunityId,
    string Name,
    ClientRef Client,
    UserRef Salesperson,
    PricingModel PricingModel,
    IReadOnlyList<BudgetLine> Budget,
    decimal? FixedAmount,
    Currency Currency,
    decimal Value,
    DateOnly? PlannedStart,
    DateTimeOffset OccurredAt
);
