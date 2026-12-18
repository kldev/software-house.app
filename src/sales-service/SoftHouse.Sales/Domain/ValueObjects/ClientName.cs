using SoftHouse.SharedKernel.Exceptions;

namespace SoftHouse.Sales.Domain.ValueObjects;

/// <summary>The client company's name, without stray spaces around or inside it.</summary>
public sealed record ClientName
{
    public const int MaxLength = 200;
    public const string RequiredMessage = "Client name is required.";
    public const string TooLongMessage = "Client name cannot exceed 200 characters.";

    private ClientName(string value) => Value = value;

    public string Value { get; }

    /// <summary>What makes two names the same client: the letters, not their case.</summary>
    public string UniqueKey => Value.ToUpperInvariant();

    public static ClientName Create(string? value)
    {
        var (name, error) = TryCreate(value);
        return name ?? throw new InvalidValueException(error!);
    }

    public static (ClientName? Value, string? Error) TryCreate(string? value)
    {
        // Split on any whitespace: "Acme   Ltd" and "Acme Ltd" are one name.
        var normalized = string.Join(
            ' ',
            (value ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
        );

        return normalized.Length switch
        {
            0 => (null, RequiredMessage),
            > MaxLength => (null, TooLongMessage),
            _ => (new ClientName(normalized), null),
        };
    }

    public override string ToString() => Value;
}
