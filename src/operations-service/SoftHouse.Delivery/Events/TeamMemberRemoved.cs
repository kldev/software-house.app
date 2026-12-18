using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Events;

/// <param name="From">The first day the person is no longer on the team.</param>
public sealed record TeamMemberRemoved(
    Guid ProjectId,
    Guid OrganizationId,
    Guid UserId,
    DateOnly From,
    UserRef RemovedBy,
    DateTimeOffset OccurredAt
);
