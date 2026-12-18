using SoftHouse.SharedKernel;

namespace SoftHouse.Delivery.Domain;

/// <summary>Approved hours of one kind of work.</summary>
public sealed record BookedHours(WorkType WorkType, decimal Hours);
