using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Delivery.Domain;

/// <summary>
/// The delivery of one won opportunity, under the same id: one sale can never become two projects. Rebuilt from its
/// stream, never stored as a document.
/// </summary>
public sealed class Project : IOrganizationDomain
{
    /// <summary>In percent of the sold hours, the highest first.</summary>
    private static readonly int[] BudgetThresholds = [100, 80];

    private readonly HashSet<(Guid TimesheetId, int Submission)> _bookedTimesheets = [];

    private int _reportedThreshold;

    private Project() { }

    public Guid Id { get; private set; }

    public OrganizationId OrganizationId { get; private set; }

    /// <summary>The sale the project comes from.</summary>
    public Guid OpportunityId { get; private set; }

    public string Name { get; private set; } = "";

    public ProjectStatus Status { get; private set; }

    /// <summary>Who runs the project; null until somebody is assigned.</summary>
    public Guid? ManagerId { get; private set; }

    /// <summary>The kinds of work that were sold.</summary>
    public IReadOnlyList<WorkType> BudgetedWork { get; private set; } = [];

    /// <summary>All the hours sold.</summary>
    public decimal BudgetHours { get; private set; }

    /// <summary>All the approved hours.</summary>
    public decimal UsedHours { get; private set; }

    public IReadOnlyList<TeamMember> Team { get; private set; } = [];

    /// <summary>In the order of their days.</summary>
    public IReadOnlyList<Milestone> Milestones { get; private set; } = [];

    public static Project Create(ProjectPlanned @event) =>
        new()
        {
            Id = @event.ProjectId,
            OrganizationId = OrganizationId.From(@event.OrganizationId),
            OpportunityId = @event.OpportunityId,
            Name = @event.Name,
            Status = ProjectStatus.Planned,
            BudgetHours = @event.Budget.Sum(line => line.Hours),
            BudgetedWork = [.. @event.Budget.Select(line => line.WorkType)],
        };

    public bool HasBooked(Guid timesheetId, int submission) =>
        _bookedTimesheets.Contains((timesheetId, submission));

    /// <summary>
    /// The threshold these hours reach, if nobody was told about it yet. Only the higher one when they pass both: there
    /// is one thing to talk about, not two.
    /// </summary>
    public int? ThresholdReachedWith(decimal hours)
    {
        var used = UsedHours + hours;
        var reached = BudgetThresholds.FirstOrDefault(percent =>
            used * 100 >= percent * BudgetHours
        );
        return reached > _reportedThreshold ? reached : null;
    }

    public void Apply(ProjectManagerAssigned @event) => ManagerId = @event.Manager.Id;

    public void Apply(ProjectStarted _) => Status = ProjectStatus.Active;

    public void Apply(ProjectPutOnHold _) => Status = ProjectStatus.OnHold;

    public void Apply(ProjectResumed _) => Status = ProjectStatus.Active;

    public void Apply(ProjectClosed _) => Status = ProjectStatus.Closed;

    public void Apply(ProjectCancelled _) => Status = ProjectStatus.Cancelled;

    public void Apply(TeamMemberAdded @event) =>
        Team = [.. Team, new TeamMember(@event.Person, @event.WorkTypes, @event.From, @event.To)];

    public void Apply(TeamMemberRemoved @event) => Team = Team.Without(@event.UserId, @event.From);

    public void Apply(MilestoneAdded @event) =>
        Milestones = Milestones.With(
            new Milestone(@event.MilestoneId, @event.Name, @event.DueOn, null)
        );

    public void Apply(MilestoneReached @event) =>
        Milestones = Milestones.Reached(@event.MilestoneId, @event.OccurredAt);

    public void Apply(MilestoneRemoved @event) =>
        Milestones = Milestones.Without(@event.MilestoneId);

    public void Apply(HoursBooked @event)
    {
        _bookedTimesheets.Add((@event.TimesheetId, @event.Submission));
        UsedHours += @event.Lines.Sum(line => line.Hours);
    }

    public void Apply(BudgetThresholdReached @event) =>
        _reportedThreshold = @event.ThresholdPercent;
}
