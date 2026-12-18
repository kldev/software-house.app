using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Validation;

namespace SoftHouse.Sales.Application;

/// <summary>What is known about a contact person, checked the same way when they are added and when they change.</summary>
public sealed record ContactValues(string Name, string? Email, string? Phone)
{
    public const string NoWayToReachMessage = "E-mail or phone is required.";

    /// <exception cref="SharedKernel.Exceptions.ValidationException">With everything that is wrong.</exception>
    public static ContactValues Create(string? name, string? email, string? phone)
    {
        var errors = new Errors();
        var contactName = errors.Take(ContactName.TryCreate(name), nameof(Name));
        // A form sends an empty field for "none".
        var noEmail = string.IsNullOrWhiteSpace(email);
        var noPhone = string.IsNullOrWhiteSpace(phone);
        var emailAddress = noEmail
            ? null
            : errors.Take(EmailAddress.TryCreate(email), nameof(Email));
        var phoneNumber = noPhone ? null : errors.Take(PhoneNumber.TryCreate(phone), nameof(Phone));
        // Beside one of the two, or a form would say it twice.
        errors.Require(!noEmail || !noPhone, NoWayToReachMessage, nameof(Email));
        errors.ThrowIfAny();
        return new ContactValues(contactName.Value, emailAddress?.Value, phoneNumber?.Value);
    }
}
