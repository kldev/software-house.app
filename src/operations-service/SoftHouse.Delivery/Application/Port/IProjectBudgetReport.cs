using SoftHouse.Delivery.Domain;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Paging;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Delivery.Application.Port;

public interface IProjectBudgetReport
{
    /// <summary>
    /// The organization's projects, the most used budget first. A change made a moment ago may not be there yet.
    /// </summary>
    Task<Slice<ProjectBudgetItem>> ListAsync(
        OrganizationId organizationId,
        ProjectBudgetFilter filter,
        PageRequest page,
        CancellationToken ct
    );
}

/// <summary>Every condition given must hold; null means "any".</summary>
public sealed record ProjectBudgetFilter(ProjectStatus? Status, PricingModel? PricingModel);

/// <param name="UsedHours">Approved hours.</param>
/// <param name="UsedPercent">Of the budget; over 100 when more was used than sold.</param>
/// <param name="Value">What the client pays by the accepted offer.</param>
/// <param name="UsedValue">What the used hours are worth at the offer's rates; null in a fixed price.</param>
/// <param name="Lines">By kind of work, in alphabetical order.</param>
public sealed record ProjectBudgetItem(
    Guid Id,
    string Name,
    string ClientName,
    ProjectStatus Status,
    PricingModel PricingModel,
    decimal BudgetHours,
    decimal UsedHours,
    decimal UsedPercent,
    Currency Currency,
    decimal Value,
    decimal? UsedValue,
    DateTimeOffset PlannedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? ClosedAt,
    IReadOnlyList<ProjectBudgetItemLine> Lines
);

/// <param name="BudgetHours">0 for work that was done but never sold.</param>
/// <param name="HourlyRate">Null in a fixed price.</param>
public sealed record ProjectBudgetItemLine(
    WorkType WorkType,
    decimal BudgetHours,
    decimal? HourlyRate,
    decimal UsedHours
);
