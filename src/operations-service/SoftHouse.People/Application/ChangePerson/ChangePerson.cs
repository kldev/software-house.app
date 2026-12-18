namespace SoftHouse.People.Application.ChangePerson;

/// <summary>All values at once; what is not changed is sent as it was.</summary>
/// <param name="ChangedBy">Who asks, from the token.</param>
public sealed record ChangePerson(
    Guid PersonId,
    Guid OrganizationId,
    string? DisplayName,
    string? Email,
    IReadOnlyList<string>? Roles,
    Guid ChangedBy
);
