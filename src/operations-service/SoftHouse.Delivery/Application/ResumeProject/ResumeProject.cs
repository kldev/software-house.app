using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Application.ResumeProject;

public sealed record ResumeProject(Guid ProjectId, Guid OrganizationId, UserRef ResumedBy);
