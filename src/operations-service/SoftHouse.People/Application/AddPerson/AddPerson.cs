namespace SoftHouse.People.Application.AddPerson;

/// <param name="PersonId">The id of their account at the identity provider.</param>
public sealed record AddPerson(
    Guid PersonId,
    Guid OrganizationId,
    string? DisplayName,
    string? Email,
    IReadOnlyList<string>? Roles
);
