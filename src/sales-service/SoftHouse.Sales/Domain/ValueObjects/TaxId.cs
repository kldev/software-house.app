using SoftHouse.SharedKernel.Exceptions;

namespace SoftHouse.Sales.Domain.ValueObjects;

/// <summary>
/// A tax or VAT number of any country, so only its shape is checked, no checksum. Kept without the separators people
/// type ("PL 000-000-00-00"), so the same number is the same value however it was written.
/// </summary>
public sealed record TaxId
{
    public const int MinLength = 5;
    public const int MaxLength = 20;
    public const string InvalidMessage =
        "Tax ID must have 5 to 20 letters or digits; spaces, dots and dashes are ignored.";

    private TaxId(string value) => Value = value;

    public string Value { get; }

    public static TaxId Create(string? value)
    {
        var (taxId, error) = TryCreate(value);
        return taxId ?? throw new InvalidValueException(error!);
    }

    public static (TaxId? Value, string? Error) TryCreate(string? value)
    {
        var normalized = WithoutSeparators(value ?? "");

        return
            normalized.Length is >= MinLength and <= MaxLength
            && normalized.All(char.IsAsciiLetterOrDigit)
            ? (new TaxId(normalized), null)
            : (null, InvalidMessage);
    }

    /// <summary>As it is kept, also for a part of a number somebody looks for.</summary>
    public static string WithoutSeparators(string value) =>
        string.Concat(value.Where(c => !char.IsWhiteSpace(c) && c is not ('-' or '.')))
            .ToUpperInvariant();

    public override string ToString() => Value;
}
