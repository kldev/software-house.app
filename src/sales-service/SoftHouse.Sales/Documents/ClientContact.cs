namespace SoftHouse.Sales.Documents;

/// <summary>
/// A person at a client to talk to. A document and not events, on purpose: these are somebody's personal data, and what
/// is corrected or removed must not stay in a history. Events hold only the id.
/// </summary>
/// <param name="Email">Null when there is a phone number.</param>
/// <param name="Phone">Null when there is an e-mail address.</param>
public sealed record ClientContact(
    Guid Id,
    Guid OrganizationId,
    Guid ClientId,
    string Name,
    string? Email,
    string? Phone
);
