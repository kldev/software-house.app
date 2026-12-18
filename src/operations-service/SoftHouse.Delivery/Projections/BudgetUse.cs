using SoftHouse.SharedKernel;

namespace SoftHouse.Delivery.Projections;

/// <summary>The hours sold for one kind of work and how many of them approved work has used.</summary>
/// <param name="HourlyRate">Null in a fixed price.</param>
/// <param name="UsedHours">More than <paramref name="Hours"/> when the budget is exceeded.</param>
public sealed record BudgetUse(
    WorkType WorkType,
    decimal Hours,
    decimal? HourlyRate,
    decimal UsedHours
)
{
    public decimal UsedPercent => Percent(UsedHours, Hours);

    /// <summary>With one decimal place; over 100 when more was used than sold.</summary>
    public static decimal Percent(decimal used, decimal sold) =>
        sold == 0 ? 0 : Math.Round(used / sold * 100, 1, MidpointRounding.AwayFromZero);
}
