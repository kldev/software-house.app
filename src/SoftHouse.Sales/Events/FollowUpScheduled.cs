using SoftHouse.Sales.Domain;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Sales.Events;

/// <summary>The salesperson of the opportunity has something to do by <paramref name="DueAt"/>.</summary>
public sealed record FollowUpScheduled(
    Guid OpportunityId,
    Guid OrganizationId,
    Guid FollowUpId,
    FollowUpKind Kind,
    DateTimeOffset DueAt,
    string Note,
    UserRef ScheduledBy,
    DateTimeOffset OccurredAt
);
