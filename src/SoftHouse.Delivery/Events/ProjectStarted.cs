using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Events;

/// <summary>The work has begun.</summary>
public sealed record ProjectStarted(
    Guid ProjectId,
    Guid OrganizationId,
    UserRef StartedBy,
    DateTimeOffset OccurredAt
);
