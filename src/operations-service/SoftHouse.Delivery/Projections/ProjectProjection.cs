using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Projections;

/// <summary>A project as the list shows it, kept by the async daemon.</summary>
public sealed record ProjectProjection(
    Guid Id,
    Guid OrganizationId,
    string Name,
    ClientRef Client,
    UserRef? Manager,
    ProjectStatus Status,
    PricingModel PricingModel,
    decimal BudgetHours,
    decimal UsedHours,
    Currency Currency,
    decimal Value,
    DateOnly? PlannedStart,
    DateTimeOffset PlannedAt
)
{
    public static ProjectProjection Create(ProjectPlanned @event) =>
        new(
            @event.ProjectId,
            @event.OrganizationId,
            @event.Name,
            @event.Client,
            null,
            ProjectStatus.Planned,
            @event.PricingModel,
            @event.Budget.Sum(line => line.Hours),
            0,
            @event.Currency,
            @event.Value,
            @event.PlannedStart,
            @event.OccurredAt
        );

    public ProjectProjection Apply(ProjectManagerAssigned @event) =>
        this with
        {
            Manager = @event.Manager,
        };

    public ProjectProjection Apply(ProjectStarted _) => this with { Status = ProjectStatus.Active };

    public ProjectProjection Apply(ProjectPutOnHold _) =>
        this with
        {
            Status = ProjectStatus.OnHold,
        };

    public ProjectProjection Apply(ProjectResumed _) => this with { Status = ProjectStatus.Active };

    public ProjectProjection Apply(ProjectClosed _) => this with { Status = ProjectStatus.Closed };

    public ProjectProjection Apply(ProjectCancelled _) =>
        this with
        {
            Status = ProjectStatus.Cancelled,
        };

    public ProjectProjection Apply(HoursBooked @event) =>
        this with
        {
            UsedHours = UsedHours + @event.Lines.Sum(line => line.Hours),
        };
}
