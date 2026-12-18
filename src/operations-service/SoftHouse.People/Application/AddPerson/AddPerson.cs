namespace SoftHouse.People.Application.AddPerson;

/// <param name="PersonId">Chosen by the caller; it will be the <c>sub</c> in their tokens.</param>
/// <param name="OpenAccount">False when they can already sign in, as the demo people.</param>
public sealed record AddPerson(
    Guid PersonId,
    Guid OrganizationId,
    string? DisplayName,
    string? Email,
    IReadOnlyList<string>? Roles,
    bool OpenAccount
);
