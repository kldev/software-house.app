namespace SoftHouse.Sales.Domain.ValueObjects;

/// <summary>First and last name of a person at a client, as they write it.</summary>
public sealed record ContactName
{
    public const int MaxLength = 200;
    public const string RequiredMessage = "Name is required.";
    public const string TooLongMessage = "Name cannot exceed 200 characters.";

    private ContactName(string value) => Value = value;

    public string Value { get; }

    public static (ContactName? Value, string? Error) TryCreate(string? value)
    {
        var trimmed = (value ?? "").Trim();
        return trimmed.Length switch
        {
            0 => (null, RequiredMessage),
            > MaxLength => (null, TooLongMessage),
            _ => (new ContactName(trimmed), null),
        };
    }

    public override string ToString() => Value;
}
