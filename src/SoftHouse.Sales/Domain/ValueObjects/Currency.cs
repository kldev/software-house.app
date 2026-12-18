namespace SoftHouse.Sales.Domain.ValueObjects;

/// <summary>The currencies the software house sells in: Poland and the rest of Europe.</summary>
public sealed record Currency
{
    public const string InvalidMessage = "Currency must be EUR or PLN.";

    private static readonly string[] Supported = ["EUR", "PLN"];

    private Currency(string code) => Code = code;

    /// <summary>The ISO 4217 code.</summary>
    public string Code { get; }

    public static (Currency? Value, string? Error) TryCreate(string? value)
    {
        var code = (value ?? "").Trim().ToUpperInvariant();
        return Supported.Contains(code) ? (new Currency(code), null) : (null, InvalidMessage);
    }

    public override string ToString() => Code;
}
