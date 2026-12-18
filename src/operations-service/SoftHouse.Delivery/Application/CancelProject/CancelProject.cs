using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Application.CancelProject;

public sealed record CancelProject(
    Guid ProjectId,
    Guid OrganizationId,
    string? Reason,
    UserRef CancelledBy
);
