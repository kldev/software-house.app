using SoftHouse.Delivery.Domain;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Events;

/// <summary>
/// Approved hours of one person's month used up a part of the budget. <c>TimesheetId</c> tells a repeated message: a
/// month is booked on a project once.
/// </summary>
public sealed record HoursBooked(
    Guid ProjectId,
    Guid OrganizationId,
    Guid TimesheetId,
    UserRef Person,
    DateOnly Month,
    IReadOnlyList<BookedHours> Lines,
    DateTimeOffset OccurredAt
);
