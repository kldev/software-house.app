using SoftHouse.Sales.Domain;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Sales.Events;

/// <summary>
/// The salesperson of the opportunity has something to do by <c>DueAt</c>. Nobody stands in <c>ScheduledBy</c> when the
/// system did it, because of the project's budget.
/// </summary>
public sealed record FollowUpScheduled(
    Guid OpportunityId,
    Guid OrganizationId,
    Guid FollowUpId,
    FollowUpKind Kind,
    DateTimeOffset DueAt,
    string Note,
    UserRef? ScheduledBy,
    DateTimeOffset OccurredAt
);
