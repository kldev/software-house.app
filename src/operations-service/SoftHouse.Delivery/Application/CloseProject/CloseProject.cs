using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Application.CloseProject;

public sealed record CloseProject(Guid ProjectId, Guid OrganizationId, UserRef ClosedBy);
