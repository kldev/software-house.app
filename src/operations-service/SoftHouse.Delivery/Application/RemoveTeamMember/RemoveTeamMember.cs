using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Application.RemoveTeamMember;

public sealed record RemoveTeamMember(
    Guid ProjectId,
    Guid OrganizationId,
    Guid UserId,
    DateOnly? From,
    UserRef RemovedBy
);
