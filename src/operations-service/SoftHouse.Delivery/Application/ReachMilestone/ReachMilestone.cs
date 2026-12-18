using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Application.ReachMilestone;

public sealed record ReachMilestone(
    Guid ProjectId,
    Guid OrganizationId,
    Guid MilestoneId,
    UserRef ReachedBy
);
