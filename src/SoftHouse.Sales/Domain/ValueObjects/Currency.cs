namespace SoftHouse.Sales.Domain.ValueObjects;

/// <summary>A three-letter currency code (ISO 4217). Only its shape is checked, not the list of currencies.</summary>
public sealed record Currency
{
    public const string InvalidMessage = "Currency must be a three-letter code, such as EUR.";

    private Currency(string code) => Code = code;

    public string Code { get; }

    public static (Currency? Value, string? Error) TryCreate(string? value)
    {
        var code = (value ?? "").Trim().ToUpperInvariant();
        return code.Length == 3 && code.All(char.IsAsciiLetterUpper)
            ? (new Currency(code), null)
            : (null, InvalidMessage);
    }

    public override string ToString() => Code;
}
