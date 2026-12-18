using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Events;

/// <summary>The delivery is over. Final.</summary>
public sealed record ProjectClosed(
    Guid ProjectId,
    Guid OrganizationId,
    UserRef ClosedBy,
    DateTimeOffset OccurredAt
);
