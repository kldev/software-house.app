namespace SoftHouse.Sales.Domain.ValueObjects;

/// <summary>What is being sold, in the salesperson's words: "Online shop". A won opportunity's project is named after it.</summary>
public sealed record OpportunityTitle
{
    public const int MaxLength = 200;
    public const string RequiredMessage = "Title is required.";
    public const string TooLongMessage = "Title cannot exceed 200 characters.";

    private OpportunityTitle(string value) => Value = value;

    public string Value { get; }

    public static (OpportunityTitle? Value, string? Error) TryCreate(string? value)
    {
        var trimmed = (value ?? "").Trim();
        return trimmed.Length switch
        {
            0 => (null, RequiredMessage),
            > MaxLength => (null, TooLongMessage),
            _ => (new OpportunityTitle(trimmed), null),
        };
    }

    public override string ToString() => Value;
}
