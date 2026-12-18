using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Timesheets.Domain;

/// <param name="Project">As it was called when the hours were booked.</param>
public sealed record TimeEntry(
    Guid Id,
    DateOnly Day,
    ProjectRef Project,
    WorkType WorkType,
    decimal Hours,
    string Description
);
