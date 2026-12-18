using SoftHouse.SharedKernel;

namespace SoftHouse.Delivery.Domain;

/// <summary>The hours sold for one kind of work.</summary>
/// <param name="HourlyRate">Null in a fixed price.</param>
public sealed record BudgetLine(WorkType WorkType, decimal Hours, decimal? HourlyRate);
