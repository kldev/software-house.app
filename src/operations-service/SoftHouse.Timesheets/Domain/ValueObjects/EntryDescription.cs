namespace SoftHouse.Timesheets.Domain.ValueObjects;

/// <summary>What was done in those hours; the client may read it on an invoice.</summary>
public sealed record EntryDescription
{
    public const int MaxLength = 500;
    public const string RequiredMessage = "Description is required.";
    public const string TooLongMessage = "Description cannot exceed 500 characters.";

    private EntryDescription(string value) => Value = value;

    public string Value { get; }

    public static (EntryDescription? Value, string? Error) TryCreate(string? value)
    {
        var trimmed = (value ?? "").Trim();
        return trimmed.Length switch
        {
            0 => (null, RequiredMessage),
            > MaxLength => (null, TooLongMessage),
            _ => (new EntryDescription(trimmed), null),
        };
    }

    public override string ToString() => Value;
}
