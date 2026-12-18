namespace SoftHouse.Delivery.Domain.ValueObjects;

/// <summary>What will be ready, in the manager's words: "First version".</summary>
public sealed record MilestoneName
{
    public const int MaxLength = 200;
    public const string RequiredMessage = "Name is required.";
    public const string TooLongMessage = "Name cannot exceed 200 characters.";

    private MilestoneName(string value) => Value = value;

    public string Value { get; }

    public static (MilestoneName? Value, string? Error) TryCreate(string? value)
    {
        var trimmed = (value ?? "").Trim();
        return trimmed.Length switch
        {
            0 => (null, RequiredMessage),
            > MaxLength => (null, TooLongMessage),
            _ => (new MilestoneName(trimmed), null),
        };
    }

    public override string ToString() => Value;
}
