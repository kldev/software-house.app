namespace SoftHouse.People.Domain.ValueObjects;

/// <summary>What a company calls itself.</summary>
public sealed record OrganizationName
{
    public const int MaxLength = 200;
    public const string RequiredMessage = "Organization name is required.";
    public const string TooLongMessage = "Organization name cannot exceed 200 characters.";

    private OrganizationName(string value) => Value = value;

    public string Value { get; }

    public static (OrganizationName? Value, string? Error) TryCreate(string? value)
    {
        var trimmed = (value ?? "").Trim();
        return trimmed.Length switch
        {
            0 => (null, RequiredMessage),
            > MaxLength => (null, TooLongMessage),
            _ => (new OrganizationName(trimmed), null),
        };
    }

    public override string ToString() => Value;
}
