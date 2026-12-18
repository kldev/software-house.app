using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Projections;

/// <summary>One project with its budget and team. Built from the stream on each read, never stored.</summary>
/// <param name="BudgetHours">All the hours sold, of every kind of work.</param>
/// <param name="Manager">Null until somebody is assigned.</param>
/// <param name="HoldReason">Only while the project is on hold.</param>
/// <param name="CancelReason">Only when the project was cancelled.</param>
/// <param name="Milestones">In the order of their days.</param>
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
    IReadOnlyList<BudgetUse> Budget,
    decimal BudgetHours,
    decimal? FixedAmount,
    Currency Currency,
    decimal Value,
    DateOnly? PlannedStart,
    DateTimeOffset PlannedAt,
    DateTimeOffset? StartedAt,
    string? HoldReason,
    DateTimeOffset? ClosedAt,
    string? CancelReason,
    DateTimeOffset? CancelledAt,
    IReadOnlyList<TeamMember> Team,
    IReadOnlyList<Milestone> Milestones
)
{
    /// <summary>Approved hours only: what waits for a manager is not here yet.</summary>
    public decimal UsedHours => Budget.Sum(line => line.UsedHours);

    public decimal UsedPercent => BudgetUse.Percent(UsedHours, BudgetHours);

    /// <summary>What the used hours are worth at the offer's rates; null in a fixed price.</summary>
    public decimal? UsedValue =>
        PricingModel == PricingModel.FixedPrice
            ? null
            : Budget.Sum(line => line.UsedHours * line.HourlyRate.GetValueOrDefault());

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
            [
                .. @event.Budget.Select(line => new BudgetUse(
                    line.WorkType,
                    line.Hours,
                    line.HourlyRate,
                    0
                )),
            ],
            @event.Budget.Sum(line => line.Hours),
            @event.FixedAmount,
            @event.Currency,
            @event.Value,
            @event.PlannedStart,
            @event.OccurredAt,
            null,
            null,
            null,
            null,
            null,
            [],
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

    public ProjectDetails Apply(ProjectCancelled @event) =>
        this with
        {
            Status = ProjectStatus.Cancelled,
            CancelReason = @event.Reason,
            CancelledAt = @event.OccurredAt,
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

    public ProjectDetails Apply(MilestoneAdded @event) =>
        this with
        {
            Milestones = Milestones.With(
                new Milestone(@event.MilestoneId, @event.Name, @event.DueOn, null)
            ),
        };

    public ProjectDetails Apply(MilestoneReached @event) =>
        this with
        {
            Milestones = Milestones.Reached(@event.MilestoneId, @event.OccurredAt),
        };

    public ProjectDetails Apply(MilestoneRemoved @event) =>
        this with
        {
            Milestones = Milestones.Without(@event.MilestoneId),
        };

    public ProjectDetails Apply(HoursBooked @event) =>
        this with
        {
            Budget =
            [
                .. Budget.Select(line =>
                    line with
                    {
                        UsedHours =
                            line.UsedHours
                            + @event
                                .Lines.Where(booked => booked.WorkType == line.WorkType)
                                .Sum(booked => booked.Hours),
                    }
                ),
            ],
        };
}
