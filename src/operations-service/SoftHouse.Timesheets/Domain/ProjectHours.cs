using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Timesheets.Domain;

/// <summary>What one project has in a month: the part its manager approves.</summary>
public sealed record ProjectHours(ProjectRef Project, decimal Hours);
