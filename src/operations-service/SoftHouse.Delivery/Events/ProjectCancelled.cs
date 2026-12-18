using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Events;

/// <summary>The work was sold but will never start. Final.</summary>
public sealed record ProjectCancelled(
    Guid ProjectId,
    Guid OrganizationId,
    string Reason,
    UserRef CancelledBy,
    DateTimeOffset OccurredAt
);
