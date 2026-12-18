namespace SoftHouse.Timesheets.Domain.ValueObjects;

/// <summary>What the person has to correct, in the manager's words.</summary>
public sealed record RejectionReason
{
    public const int MaxLength = 500;
    public const string RequiredMessage = "Reason is required.";
    public const string TooLongMessage = "Reason cannot exceed 500 characters.";

    private RejectionReason(string value) => Value = value;

    public string Value { get; }

    public static (RejectionReason? Value, string? Error) TryCreate(string? value)
    {
        var trimmed = (value ?? "").Trim();
        return trimmed.Length switch
        {
            0 => (null, RequiredMessage),
            > MaxLength => (null, TooLongMessage),
            _ => (new RejectionReason(trimmed), null),
        };
    }

    public override string ToString() => Value;
}
