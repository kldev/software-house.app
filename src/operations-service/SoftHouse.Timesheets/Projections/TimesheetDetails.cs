using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.Timesheets.Domain;
using SoftHouse.Timesheets.Events;

namespace SoftHouse.Timesheets.Projections;

/// <summary>A person's month with its entries. Built from the stream on each read, never stored.</summary>
/// <param name="Month">Its first day.</param>
/// <param name="Submission">How many times it was sent for approval.</param>
/// <param name="Entries">In the order they were booked.</param>
/// <param name="Projects">What was sent for approval the last time; empty while the person is changing it again.</param>
/// <param name="Rejection">Why it came back; null once it is sent again.</param>
/// <param name="Correction">Why an approved month was opened again; null once it is approved again.</param>
public sealed record TimesheetDetails(
    Guid Id,
    Guid OrganizationId,
    UserRef Person,
    DateOnly Month,
    TimesheetStatus Status,
    int Submission,
    IReadOnlyList<TimeEntry> Entries,
    IReadOnlyList<ProjectApproval> Projects,
    Rejection? Rejection,
    Correction? Correction
)
{
    public decimal TotalHours => Entries.Sum(entry => entry.Hours);

    public static TimesheetDetails Create(TimesheetOpened @event) =>
        Empty(@event.TimesheetId, @event.OrganizationId, @event.Person, @event.Month);

    public static TimesheetDetails Empty(
        Guid id,
        Guid organizationId,
        UserRef person,
        DateOnly month
    ) => new(id, organizationId, person, month, TimesheetStatus.Open, 0, [], [], null, null);

    public TimesheetDetails Apply(TimeEntryLogged @event) =>
        this with
        {
            Entries = [.. Entries, @event.Entry],
        };

    public TimesheetDetails Apply(TimeEntryChanged @event) =>
        this with
        {
            Entries =
            [
                .. Entries.Select(entry => entry.Id == @event.Entry.Id ? @event.Entry : entry),
            ],
        };

    public TimesheetDetails Apply(TimeEntryRemoved @event) =>
        this with
        {
            Entries = [.. Entries.Where(entry => entry.Id != @event.EntryId)],
        };

    public TimesheetDetails Apply(TimesheetSubmitted @event) =>
        this with
        {
            Status = TimesheetStatus.Submitted,
            Submission = @event.Submission,
            Projects =
            [
                .. @event.Projects.Select(part => new ProjectApproval(
                    part.Project,
                    part.Hours,
                    null,
                    null
                )),
            ],
            Rejection = null,
        };

    public TimesheetDetails Apply(ProjectHoursApproved @event) =>
        this with
        {
            Projects =
            [
                .. Projects.Select(part =>
                    part.Project.Id == @event.Project.Id
                        ? part with
                        {
                            ApprovedBy = @event.ApprovedBy,
                            ApprovedAt = @event.OccurredAt,
                        }
                        : part
                ),
            ],
        };

    public TimesheetDetails Apply(TimesheetFullyApproved _) =>
        this with
        {
            Status = TimesheetStatus.Approved,
            Correction = null,
        };

    public TimesheetDetails Apply(TimesheetCorrectionStarted @event) =>
        this with
        {
            Status = TimesheetStatus.Correcting,
            Projects = [],
            Correction = new Correction(
                @event.Reason,
                [.. Projects.Select(part => new ProjectHours(part.Project, part.Hours))]
            ),
        };

    public TimesheetDetails Apply(TimesheetRejected @event) =>
        this with
        {
            Status = TimesheetStatus.Rejected,
            Projects = [],
            Rejection = new Rejection(@event.Project, @event.Reason, @event.RejectedBy),
        };
}

/// <param name="ApprovedBy">Null while it waits for the project's manager.</param>
public sealed record ProjectApproval(
    ProjectRef Project,
    decimal Hours,
    UserRef? ApprovedBy,
    DateTimeOffset? ApprovedAt
);

public sealed record Rejection(ProjectRef Project, string Reason, UserRef RejectedBy);

/// <param name="Approved">The hours before the correction. The budgets keep them until it is approved.</param>
public sealed record Correction(string Reason, IReadOnlyList<ProjectHours> Approved);
