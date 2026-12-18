namespace SoftHouse.Delivery.Domain.ValueObjects;

/// <summary>Why the work stopped for a while or never started, in the manager's words.</summary>
public sealed record StatusReason
{
    public const int MaxLength = 500;
    public const string RequiredMessage = "Reason is required.";
    public const string TooLongMessage = "Reason cannot exceed 500 characters.";

    private StatusReason(string value) => Value = value;

    public string Value { get; }

    public static (StatusReason? Value, string? Error) TryCreate(string? value)
    {
        var trimmed = (value ?? "").Trim();
        return trimmed.Length switch
        {
            0 => (null, RequiredMessage),
            > MaxLength => (null, TooLongMessage),
            _ => (new StatusReason(trimmed), null),
        };
    }

    public override string ToString() => Value;
}
