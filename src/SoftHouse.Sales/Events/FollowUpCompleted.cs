using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Sales.Events;

public sealed record FollowUpCompleted(
    Guid OpportunityId,
    Guid OrganizationId,
    Guid FollowUpId,
    UserRef CompletedBy,
    DateTimeOffset OccurredAt
);
