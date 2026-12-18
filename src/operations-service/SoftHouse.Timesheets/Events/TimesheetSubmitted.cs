using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.Timesheets.Domain;

namespace SoftHouse.Timesheets.Events;

/// <summary>
/// The person sent the month for approval. <c>Submission</c> counts from 1; <c>Projects</c> are the parts to approve,
/// each by the manager of its project.
/// </summary>
public sealed record TimesheetSubmitted(
    Guid TimesheetId,
    Guid OrganizationId,
    UserRef Person,
    int Submission,
    IReadOnlyList<ProjectHours> Projects,
    DateTimeOffset OccurredAt
);
