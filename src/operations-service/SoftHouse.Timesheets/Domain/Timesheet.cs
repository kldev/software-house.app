using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.Timesheets.Contracts;
using SoftHouse.Timesheets.Events;

namespace SoftHouse.Timesheets.Domain;

/// <summary>One month of one person, with all the hours they booked. Rebuilt from its stream, never stored.</summary>
public sealed class Timesheet : IOrganizationDomain
{
    private readonly Dictionary<Guid, TimeEntry> _entries = [];

    private readonly Dictionary<Guid, ProjectRef> _waiting = [];

    /// <summary>As of the last approval of the whole month; empty before the first one.</summary>
    private IReadOnlyList<ProjectHours> _approvedProjects = [];

    private IReadOnlyList<ApprovedHours> _approvedWork = [];

    private Timesheet() { }

    public Guid Id { get; private set; }

    public OrganizationId OrganizationId { get; private set; }

    public UserRef Person { get; private set; } = null!;

    /// <summary>Its first day.</summary>
    public DateOnly Month { get; private set; }

    public TimesheetStatus Status { get; private set; }

    /// <summary>How many times it was sent for approval.</summary>
    public int Submission { get; private set; }

    public bool CanBeChanged =>
        Status is TimesheetStatus.Open or TimesheetStatus.Rejected or TimesheetStatus.Correcting;

    /// <summary>How many projects of this submission nobody has approved yet.</summary>
    public int WaitingCount => _waiting.Count;

    public static Timesheet Create(TimesheetOpened @event) =>
        new()
        {
            Id = @event.TimesheetId,
            OrganizationId = OrganizationId.From(@event.OrganizationId),
            Person = @event.Person,
            Month = @event.Month,
            Status = TimesheetStatus.Open,
        };

    public bool HasEntry(Guid entryId) => _entries.ContainsKey(entryId);

    /// <summary>Without the entry that is being changed (<paramref name="except"/>): its old hours do not count.</summary>
    public decimal HoursOn(DateOnly day, Guid? except) =>
        _entries
            .Values.Where(entry => entry.Day == day && entry.Id != except)
            .Sum(entry => entry.Hours);

    /// <summary>The project, when it still waits for its manager in this submission.</summary>
    public ProjectRef? Waiting(Guid projectId) => _waiting.GetValueOrDefault(projectId);

    /// <summary>
    /// The parts to approve. After a correction also an approved project with no hours left: taking them away is its
    /// manager's decision too.
    /// </summary>
    public IReadOnlyList<ProjectHours> HoursPerProject()
    {
        var current = CurrentPerProject();
        return
        [
            .. current,
            .. _approvedProjects
                .Where(approved => current.All(part => part.Project.Id != approved.Project.Id))
                .Select(approved => approved with { Hours = 0 }),
        ];
    }

    /// <summary>
    /// What the budgets do not know yet: all the hours the first time, the difference after a correction. Empty when the
    /// sums are the same.
    /// </summary>
    public IReadOnlyList<ApprovedHours> HoursSinceApproval() =>
        [
            .. CurrentPerWorkType()
                .Concat(_approvedWork.Select(line => line with { Hours = -line.Hours }))
                .GroupBy(line => (line.ProjectId, line.WorkType))
                .Select(work => new ApprovedHours(
                    work.Key.ProjectId,
                    work.Key.WorkType,
                    work.Sum(line => line.Hours)
                ))
                .Where(line => line.Hours != 0),
        ];

    public void Apply(TimeEntryLogged @event) => _entries[@event.Entry.Id] = @event.Entry;

    public void Apply(TimeEntryChanged @event) => _entries[@event.Entry.Id] = @event.Entry;

    public void Apply(TimeEntryRemoved @event) => _entries.Remove(@event.EntryId);

    public void Apply(TimesheetSubmitted @event)
    {
        Status = TimesheetStatus.Submitted;
        Submission = @event.Submission;
        _waiting.Clear();
        foreach (var (project, _) in @event.Projects)
            _waiting[project.Id] = project;
    }

    public void Apply(ProjectHoursApproved @event) => _waiting.Remove(@event.Project.Id);

    public void Apply(TimesheetFullyApproved _)
    {
        Status = TimesheetStatus.Approved;
        _approvedProjects = CurrentPerProject();
        _approvedWork = CurrentPerWorkType();
    }

    public void Apply(TimesheetCorrectionStarted _) => Status = TimesheetStatus.Correcting;

    public void Apply(TimesheetRejected _)
    {
        Status = TimesheetStatus.Rejected;
        _waiting.Clear();
    }

    private IReadOnlyList<ProjectHours> CurrentPerProject() =>
        [
            .. _entries
                .Values.GroupBy(entry => entry.Project.Id)
                .Select(project => new ProjectHours(
                    project.Last().Project,
                    project.Sum(entry => entry.Hours)
                )),
        ];

    private IReadOnlyList<ApprovedHours> CurrentPerWorkType() =>
        [
            .. _entries
                .Values.GroupBy(entry => (entry.Project.Id, entry.WorkType))
                .Select(work => new ApprovedHours(
                    work.Key.Id,
                    work.Key.WorkType,
                    work.Sum(entry => entry.Hours)
                )),
        ];
}
