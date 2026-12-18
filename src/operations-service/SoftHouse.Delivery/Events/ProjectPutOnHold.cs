using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Events;

/// <summary>The work has stopped for a while.</summary>
public sealed record ProjectPutOnHold(
    Guid ProjectId,
    Guid OrganizationId,
    string Reason,
    UserRef PutOnHoldBy,
    DateTimeOffset OccurredAt
);
