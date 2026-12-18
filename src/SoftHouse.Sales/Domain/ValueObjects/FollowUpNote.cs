namespace SoftHouse.Sales.Domain.ValueObjects;

/// <summary>What the follow-up is about: "Ask about the budget".</summary>
public sealed record FollowUpNote
{
    public const int MaxLength = 500;
    public const string RequiredMessage = "Note is required.";
    public const string TooLongMessage = "Note cannot exceed 500 characters.";

    private FollowUpNote(string value) => Value = value;

    public string Value { get; }

    public static (FollowUpNote? Value, string? Error) TryCreate(string? value)
    {
        var trimmed = (value ?? "").Trim();
        return trimmed.Length switch
        {
            0 => (null, RequiredMessage),
            > MaxLength => (null, TooLongMessage),
            _ => (new FollowUpNote(trimmed), null),
        };
    }

    public override string ToString() => Value;
}
