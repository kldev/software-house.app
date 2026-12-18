using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.Delivery.Projections;

/// <summary>One project with its budget. Built from the stream on each read, never stored.</summary>
/// <param name="BudgetHours">All the hours sold, of every kind of work.</param>
/// <param name="Value">What the client pays by the accepted offer.</param>
public sealed record ProjectDetails(
    Guid Id,
    Guid OrganizationId,
    string Name,
    ClientRef Client,
    UserRef Salesperson,
    ProjectStatus Status,
    PricingModel PricingModel,
    IReadOnlyList<BudgetLine> Budget,
    decimal BudgetHours,
    decimal? FixedAmount,
    Currency Currency,
    decimal Value,
    DateOnly? PlannedStart,
    DateTimeOffset PlannedAt
)
{
    public static ProjectDetails Create(ProjectPlanned @event) =>
        new(
            @event.ProjectId,
            @event.OrganizationId,
            @event.Name,
            @event.Client,
            @event.Salesperson,
            ProjectStatus.Planned,
            @event.PricingModel,
            @event.Budget,
            @event.Budget.Sum(line => line.Hours),
            @event.FixedAmount,
            @event.Currency,
            @event.Value,
            @event.PlannedStart,
            @event.OccurredAt
        );
}
