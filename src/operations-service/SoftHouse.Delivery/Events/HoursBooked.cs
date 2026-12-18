using SoftHouse.Delivery.Domain;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Events;

/// <summary>
/// Approved hours of one person's month used up a part of the budget, or a correction of that month changed them by these
/// hours, also negative. <c>TimesheetId</c> and <c>Submission</c> tell a repeated message.
/// </summary>
/// <param name="Submission">0 in events from before months could be corrected.</param>
public sealed record HoursBooked(
    Guid ProjectId,
    Guid OrganizationId,
    Guid TimesheetId,
    int Submission,
    UserRef Person,
    DateOnly Month,
    IReadOnlyList<BookedHours> Lines,
    DateTimeOffset OccurredAt
);
