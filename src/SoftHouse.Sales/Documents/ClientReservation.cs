namespace SoftHouse.Sales.Documents;

/// <summary>
/// One name or tax ID in use in one organization. The unique index over (OrganizationId, Kind, Key) is what makes it
/// unique; an event stream cannot have one.
/// </summary>
public sealed record ClientReservation(
    Guid Id,
    Guid OrganizationId,
    ClientReservationKind Kind,
    string Key,
    Guid ClientId
);

/// <summary>Stored as numbers: never renumber.</summary>
public enum ClientReservationKind
{
    Name = 1,
    TaxId = 2,
}
