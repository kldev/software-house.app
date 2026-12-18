using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Events;

public sealed record MilestoneAdded(
    Guid ProjectId,
    Guid OrganizationId,
    Guid MilestoneId,
    string Name,
    DateOnly DueOn,
    UserRef AddedBy,
    DateTimeOffset OccurredAt
);
