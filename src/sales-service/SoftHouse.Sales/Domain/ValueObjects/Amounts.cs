using System.Diagnostics.CodeAnalysis;

namespace SoftHouse.Sales.Domain.ValueObjects;

internal static class Amounts
{
    /// <summary>Positive, at most <paramref name="max"/>, with up to two decimal places: money or hours.</summary>
    public static bool IsValid([NotNullWhen(true)] decimal? value, decimal max) =>
        value is > 0 && value <= max && decimal.Round(value.Value, 2) == value;
}
