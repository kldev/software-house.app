using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Application.HoldProject;

public sealed record HoldProject(
    Guid ProjectId,
    Guid OrganizationId,
    string? Reason,
    UserRef PutOnHoldBy
);
