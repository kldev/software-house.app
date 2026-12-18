namespace SoftHouse.Sales.Application.RemoveClientContact;

public sealed record RemoveClientContact(Guid ClientId, Guid ContactId, Guid OrganizationId);
