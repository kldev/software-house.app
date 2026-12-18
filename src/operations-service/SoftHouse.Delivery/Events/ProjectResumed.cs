using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Events;

/// <summary>The work goes on after a hold.</summary>
public sealed record ProjectResumed(
    Guid ProjectId,
    Guid OrganizationId,
    UserRef ResumedBy,
    DateTimeOffset OccurredAt
);
