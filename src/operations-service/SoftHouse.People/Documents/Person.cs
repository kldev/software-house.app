namespace SoftHouse.People.Documents;

/// <summary>
/// Somebody who works in an organization. A document and not events, on purpose: these are personal data, and what is
/// corrected must not stay in a history.
/// </summary>
/// <param name="Id">The same as the id of their account at the identity provider (<c>sub</c> in a token).</param>
/// <param name="Roles">
/// Names from <see cref="SharedKernel.Security.Roles"/>, for choosing people. What a caller may do is decided by the roles
/// in their token.
/// </param>
public sealed record Person(
    Guid Id,
    Guid OrganizationId,
    string DisplayName,
    string Email,
    IReadOnlyList<string> Roles
);
