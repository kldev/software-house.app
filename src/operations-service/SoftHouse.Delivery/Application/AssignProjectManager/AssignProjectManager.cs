using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Application.AssignProjectManager;

public sealed record AssignProjectManager(
    Guid ProjectId,
    Guid OrganizationId,
    Guid? ManagerId,
    UserRef AssignedBy
);
