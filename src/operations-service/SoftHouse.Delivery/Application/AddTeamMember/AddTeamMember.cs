using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Application.AddTeamMember;

public sealed record AddTeamMember(
    Guid ProjectId,
    Guid OrganizationId,
    Guid? UserId,
    IReadOnlyList<WorkType>? WorkTypes,
    DateOnly? From,
    DateOnly? To,
    UserRef AddedBy
);
