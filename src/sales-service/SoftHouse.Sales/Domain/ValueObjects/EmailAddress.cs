using System.Net.Mail;

namespace SoftHouse.Sales.Domain.ValueObjects;

/// <summary>An address that looks like one; whether it is read by anybody only a message can tell.</summary>
public sealed record EmailAddress
{
    /// <summary>The longest one that can be delivered to.</summary>
    public const int MaxLength = 254;
    public const string InvalidMessage = "E-mail must be an address like name@example.com.";

    private EmailAddress(string value) => Value = value;

    public string Value { get; }

    public static (EmailAddress? Value, string? Error) TryCreate(string? value)
    {
        var trimmed = (value ?? "").Trim();
        // The parser also takes "Jo <jo@example.com>", which is more than an address.
        return
            trimmed.Length is > 0 and <= MaxLength
            && !trimmed.Any(char.IsWhiteSpace)
            && MailAddress.TryCreate(trimmed, out var parsed)
            && parsed.Address == trimmed
            && parsed.Host.Contains('.')
            ? (new EmailAddress(trimmed), null)
            : (null, InvalidMessage);
    }

    public override string ToString() => Value;
}
