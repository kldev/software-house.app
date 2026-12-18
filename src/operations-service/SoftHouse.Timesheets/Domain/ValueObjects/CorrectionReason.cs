namespace SoftHouse.Timesheets.Domain.ValueObjects;

/// <summary>What was wrong in an approved month; its managers read it before they approve again.</summary>
public sealed record CorrectionReason
{
    public const int MaxLength = 500;
    public const string RequiredMessage = "Reason is required.";
    public const string TooLongMessage = "Reason cannot exceed 500 characters.";

    private CorrectionReason(string value) => Value = value;

    public string Value { get; }

    public static (CorrectionReason? Value, string? Error) TryCreate(string? value)
    {
        var trimmed = (value ?? "").Trim();
        return trimmed.Length switch
        {
            0 => (null, RequiredMessage),
            > MaxLength => (null, TooLongMessage),
            _ => (new CorrectionReason(trimmed), null),
        };
    }

    public override string ToString() => Value;
}
