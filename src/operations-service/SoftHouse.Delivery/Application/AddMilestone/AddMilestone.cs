using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Application.AddMilestone;

public sealed record AddMilestone(
    Guid ProjectId,
    Guid OrganizationId,
    string? Name,
    DateOnly? DueOn,
    UserRef AddedBy
);
