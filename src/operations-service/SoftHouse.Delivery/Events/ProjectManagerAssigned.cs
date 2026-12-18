using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Events;

/// <summary>From now on this person runs the project, instead of whoever did before.</summary>
public sealed record ProjectManagerAssigned(
    Guid ProjectId,
    Guid OrganizationId,
    UserRef Manager,
    UserRef AssignedBy,
    DateTimeOffset OccurredAt
);
