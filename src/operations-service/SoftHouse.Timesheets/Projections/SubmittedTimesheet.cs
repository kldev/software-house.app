using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.Timesheets.Domain;
using SoftHouse.Timesheets.Events;

namespace SoftHouse.Timesheets.Projections;

/// <summary>What of a month waits for which project's manager, kept by the async daemon for their list.</summary>
/// <param name="Waiting">The parts nobody has decided about; empty unless the month waits for approval.</param>
/// <param name="WaitingProjectIds">The same projects, in a shape the database can search.</param>
public sealed record SubmittedTimesheet(
    Guid Id,
    Guid OrganizationId,
    UserRef Person,
    DateOnly Month,
    int Submission,
    DateTimeOffset? SubmittedAt,
    IReadOnlyList<ProjectHours> Waiting,
    IReadOnlyList<Guid> WaitingProjectIds
)
{
    public static SubmittedTimesheet Create(TimesheetOpened @event) =>
        new(
            @event.TimesheetId,
            @event.OrganizationId,
            @event.Person,
            @event.Month,
            0,
            null,
            [],
            []
        );

    public SubmittedTimesheet Apply(TimesheetSubmitted @event) =>
        WaitingFor(@event.Projects) with
        {
            Submission = @event.Submission,
            SubmittedAt = @event.OccurredAt,
        };

    public SubmittedTimesheet Apply(ProjectHoursApproved @event) =>
        WaitingFor([.. Waiting.Where(part => part.Project.Id != @event.Project.Id)]);

    public SubmittedTimesheet Apply(TimesheetRejected _) => WaitingFor([]);

    private SubmittedTimesheet WaitingFor(IReadOnlyList<ProjectHours> parts) =>
        this with
        {
            Waiting = parts,
            WaitingProjectIds = [.. parts.Select(part => part.Project.Id)],
        };
}
