using SoftHouse.SharedKernel;

namespace SoftHouse.Sales.Domain;

/// <summary>Estimated hours of one kind of work.</summary>
/// <param name="HourlyRate">What the client pays per hour; null in a fixed price, where the hours are only our estimate.</param>
public sealed record OfferLine(WorkType WorkType, decimal Hours, decimal? HourlyRate);
