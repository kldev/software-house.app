using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Events;

/// <summary>It was a mistake or the plan has changed; only before it is reached.</summary>
public sealed record MilestoneRemoved(
    Guid ProjectId,
    Guid OrganizationId,
    Guid MilestoneId,
    UserRef RemovedBy,
    DateTimeOffset OccurredAt
);
