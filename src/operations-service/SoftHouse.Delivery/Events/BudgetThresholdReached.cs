namespace SoftHouse.Delivery.Events;

/// <summary>The hours booked just before this event used so much of the budget. Once per threshold.</summary>
public sealed record BudgetThresholdReached(
    Guid ProjectId,
    Guid OrganizationId,
    int ThresholdPercent,
    decimal UsedHours,
    decimal BudgetHours,
    DateTimeOffset OccurredAt
);
