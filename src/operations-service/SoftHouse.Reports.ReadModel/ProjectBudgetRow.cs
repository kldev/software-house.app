namespace SoftHouse.Reports.ReadModel;

/// <summary>
/// One project in <c>reports.project_budget</c>. Meant to be read with plain SQL too, so names instead of numbers
/// stand for the status, the pricing model and the currency.
/// </summary>
public sealed class ProjectBudgetRow
{
    public Guid Id { get; init; }

    public Guid OrganizationId { get; init; }

    public string Name { get; init; } = "";

    public string ClientName { get; init; } = "";

    public string Status { get; set; } = "";

    public string PricingModel { get; init; } = "";

    public decimal BudgetHours { get; init; }

    /// <summary>Approved hours.</summary>
    public decimal UsedHours { get; set; }

    /// <summary>Of the budget; over 100 when more was used than sold.</summary>
    public decimal UsedPercent { get; set; }

    public string Currency { get; init; } = "";

    /// <summary>What the client pays by the accepted offer.</summary>
    public decimal Value { get; init; }

    /// <summary>What the used hours are worth at the offer's rates; null in a fixed price.</summary>
    public decimal? UsedValue { get; set; }

    public DateTimeOffset PlannedAt { get; init; }

    public DateTimeOffset? StartedAt { get; set; }

    public DateTimeOffset? ClosedAt { get; set; }

    /// <summary>When the last event in the row was stored.</summary>
    public DateTimeOffset UpdatedAt { get; set; }

    public List<ProjectBudgetLineRow> Lines { get; init; } = [];
}

/// <summary>One kind of work of a project, in <c>reports.project_budget_line</c>.</summary>
public sealed class ProjectBudgetLineRow
{
    public string WorkType { get; init; } = "";

    /// <summary>0 for work that was done but never sold.</summary>
    public decimal BudgetHours { get; init; }

    /// <summary>Null in a fixed price.</summary>
    public decimal? HourlyRate { get; init; }

    public decimal UsedHours { get; set; }
}
