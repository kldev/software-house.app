namespace SoftHouse.Sales.Domain.ValueObjects;

/// <summary>Why the client did not buy, in the salesperson's words.</summary>
public sealed record LostReason
{
    public const int MaxLength = 500;
    public const string RequiredMessage = "Reason is required.";
    public const string TooLongMessage = "Reason cannot exceed 500 characters.";

    private LostReason(string value) => Value = value;

    public string Value { get; }

    public static (LostReason? Value, string? Error) TryCreate(string? value)
    {
        var trimmed = (value ?? "").Trim();
        return trimmed.Length switch
        {
            0 => (null, RequiredMessage),
            > MaxLength => (null, TooLongMessage),
            _ => (new LostReason(trimmed), null),
        };
    }

    public override string ToString() => Value;
}
