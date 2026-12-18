using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Projections;

/// <summary>One project with its budget and team. Built from the stream on each read, never stored.</summary>
/// <param name="BudgetHours">All the hours sold, of every kind of work.</param>
/// <param name="Manager">Null until somebody is assigned.</param>
/// <param name="HoldReason">Only while the project is on hold.</param>
/// <param name="Value">What the client pays by the accepted offer.</param>
public sealed record ProjectDetails(
    Guid Id,
    Guid OrganizationId,
    string Name,
    ClientRef Client,
    UserRef Salesperson,
    UserRef? Manager,
    ProjectStatus Status,
    PricingModel PricingModel,
    IReadOnlyList<BudgetLine> Budget,
    decimal BudgetHours,
    decimal? FixedAmount,
    Currency Currency,
    decimal Value,
    DateOnly? PlannedStart,
    DateTimeOffset PlannedAt,
    DateTimeOffset? StartedAt,
    string? HoldReason,
    DateTimeOffset? ClosedAt,
    IReadOnlyList<TeamMember> Team
)
{
    public static ProjectDetails Create(ProjectPlanned @event) =>
        new(
            @event.ProjectId,
            @event.OrganizationId,
            @event.Name,
            @event.Client,
            @event.Salesperson,
            null,
            ProjectStatus.Planned,
            @event.PricingModel,
            @event.Budget,
            @event.Budget.Sum(line => line.Hours),
            @event.FixedAmount,
            @event.Currency,
            @event.Value,
            @event.PlannedStart,
            @event.OccurredAt,
            null,
            null,
            null,
            []
        );

    public ProjectDetails Apply(ProjectManagerAssigned @event) =>
        this with
        {
            Manager = @event.Manager,
        };

    public ProjectDetails Apply(ProjectStarted @event) =>
        this with
        {
            Status = ProjectStatus.Active,
            StartedAt = @event.OccurredAt,
        };

    public ProjectDetails Apply(ProjectPutOnHold @event) =>
        this with
        {
            Status = ProjectStatus.OnHold,
            HoldReason = @event.Reason,
        };

    public ProjectDetails Apply(ProjectResumed _) =>
        this with
        {
            Status = ProjectStatus.Active,
            HoldReason = null,
        };

    public ProjectDetails Apply(ProjectClosed @event) =>
        this with
        {
            Status = ProjectStatus.Closed,
            HoldReason = null,
            ClosedAt = @event.OccurredAt,
        };

    public ProjectDetails Apply(TeamMemberAdded @event) =>
        this with
        {
            Team =
            [
                .. Team,
                new TeamMember(@event.Person, @event.WorkTypes, @event.From, @event.To),
            ],
        };

    public ProjectDetails Apply(TeamMemberRemoved @event) =>
        this with
        {
            Team = Team.Without(@event.UserId, @event.From),
        };
}
