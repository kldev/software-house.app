namespace SoftHouse.Sales.Application.AddClientContact;

public sealed record AddClientContact(
    Guid ClientId,
    Guid OrganizationId,
    string? Name,
    string? Email,
    string? Phone
);
