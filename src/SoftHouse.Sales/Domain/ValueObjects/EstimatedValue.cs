namespace SoftHouse.Sales.Domain.ValueObjects;

/// <summary>What the salesperson expects the opportunity to be worth, before there is an offer.</summary>
public sealed record EstimatedValue
{
    public const decimal Max = 1_000_000_000m;
    public const string InvalidMessage =
        "Estimated value must be positive, at most 1,000,000,000, with up to two decimal places.";

    private EstimatedValue(decimal amount) => Amount = amount;

    public decimal Amount { get; }

    public static (EstimatedValue? Value, string? Error) TryCreate(decimal? value) =>
        value is > 0 and <= Max && decimal.Round(value.Value, 2) == value
            ? (new EstimatedValue(value.Value), null)
            : (null, InvalidMessage);
}
