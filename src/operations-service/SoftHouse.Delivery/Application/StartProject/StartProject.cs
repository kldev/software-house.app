using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Application.StartProject;

public sealed record StartProject(Guid ProjectId, Guid OrganizationId, UserRef StartedBy);
