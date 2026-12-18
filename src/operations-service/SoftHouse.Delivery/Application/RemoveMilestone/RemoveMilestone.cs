using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Application.RemoveMilestone;

public sealed record RemoveMilestone(
    Guid ProjectId,
    Guid OrganizationId,
    Guid MilestoneId,
    UserRef RemovedBy
);
