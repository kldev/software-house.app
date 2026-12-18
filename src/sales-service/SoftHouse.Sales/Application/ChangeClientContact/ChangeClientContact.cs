namespace SoftHouse.Sales.Application.ChangeClientContact;

/// <summary>Replaces everything known about the person.</summary>
public sealed record ChangeClientContact(
    Guid ClientId,
    Guid ContactId,
    Guid OrganizationId,
    string? Name,
    string? Email,
    string? Phone
);
