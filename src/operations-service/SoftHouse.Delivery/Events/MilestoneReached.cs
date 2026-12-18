using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Events;

/// <summary>It is final.</summary>
public sealed record MilestoneReached(
    Guid ProjectId,
    Guid OrganizationId,
    Guid MilestoneId,
    UserRef ReachedBy,
    DateTimeOffset OccurredAt
);
