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
    private readonly HashSet<Guid> _bookedTimesheets = [];

    private Project() { }

    public Guid Id { get; private set; }

    public OrganizationId OrganizationId { get; private set; }

    public ProjectStatus Status { get; private set; }

    /// <summary>Who runs the project; null until somebody is assigned.</summary>
    public Guid? ManagerId { get; private set; }

    /// <summary>The kinds of work that were sold.</summary>
    public IReadOnlyList<WorkType> BudgetedWork { get; private set; } = [];

    public IReadOnlyList<TeamMember> Team { get; private set; } = [];

    public static Project Create(ProjectPlanned @event) =>
        new()
        {
            Id = @event.ProjectId,
            OrganizationId = OrganizationId.From(@event.OrganizationId),
            Status = ProjectStatus.Planned,
            BudgetedWork = [.. @event.Budget.Select(line => line.WorkType)],
        };

    public bool HasBooked(Guid timesheetId) => _bookedTimesheets.Contains(timesheetId);

    public void Apply(ProjectManagerAssigned @event) => ManagerId = @event.Manager.Id;

    public void Apply(ProjectStarted _) => Status = ProjectStatus.Active;

    public void Apply(ProjectPutOnHold _) => Status = ProjectStatus.OnHold;

    public void Apply(ProjectResumed _) => Status = ProjectStatus.Active;

    public void Apply(ProjectClosed _) => Status = ProjectStatus.Closed;

    public void Apply(TeamMemberAdded @event) =>
        Team = [.. Team, new TeamMember(@event.Person, @event.WorkTypes, @event.From, @event.To)];

    public void Apply(TeamMemberRemoved @event) => Team = Team.Without(@event.UserId, @event.From);

    public void Apply(HoursBooked @event) => _bookedTimesheets.Add(@event.TimesheetId);
}
