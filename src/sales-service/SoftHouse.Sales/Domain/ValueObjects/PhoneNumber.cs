namespace SoftHouse.Sales.Domain.ValueObjects;

/// <summary>A phone number of any country, kept as it was written: people group the digits in their own way.</summary>
public sealed record PhoneNumber
{
    public const int MinDigits = 6;

    /// <summary>The longest international number.</summary>
    public const int MaxDigits = 15;
    public const int MaxLength = 30;
    public const string InvalidMessage =
        "Phone must have 6 to 15 digits; a plus in front, spaces, dashes and brackets are fine.";

    private PhoneNumber(string value) => Value = value;

    public string Value { get; }

    public static (PhoneNumber? Value, string? Error) TryCreate(string? value)
    {
        var trimmed = (value ?? "").Trim();
        var afterPlus = trimmed.StartsWith('+') ? trimmed[1..] : trimmed;
        return
            trimmed.Length <= MaxLength
            && afterPlus.All(c => char.IsAsciiDigit(c) || c is ' ' or '-' or '(' or ')')
            && afterPlus.Count(char.IsAsciiDigit) is >= MinDigits and <= MaxDigits
            ? (new PhoneNumber(trimmed), null)
            : (null, InvalidMessage);
    }

    public override string ToString() => Value;
}
