using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Events;

/// <param name="WorkTypes">What the person may book hours on.</param>
/// <param name="To">The last day, included; null while it is open.</param>
public sealed record TeamMemberAdded(
    Guid ProjectId,
    Guid OrganizationId,
    UserRef Person,
    IReadOnlyList<WorkType> WorkTypes,
    DateOnly From,
    DateOnly? To,
    UserRef AddedBy,
    DateTimeOffset OccurredAt
);
