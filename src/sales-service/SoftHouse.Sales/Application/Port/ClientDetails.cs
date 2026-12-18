using SoftHouse.Sales.Domain;

namespace SoftHouse.Sales.Application.Port;

/// <summary>One client with the people to talk to there, by name.</summary>
public sealed record ClientDetails(
    Guid Id,
    string Name,
    string? TaxId,
    Industry? Industry,
    DateTimeOffset RegisteredAt,
    IReadOnlyList<ContactPerson> Contacts
);

public sealed record ContactPerson(Guid Id, string Name, string? Email, string? Phone);
