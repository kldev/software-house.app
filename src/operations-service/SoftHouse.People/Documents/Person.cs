namespace SoftHouse.People.Documents;

/// <summary>
/// Somebody who works in an organization. A document and not events, on purpose: these are personal data, and what is
/// corrected must not stay in a history.
/// </summary>
/// <param name="Id">The <c>sub</c> in their tokens.</param>
/// <param name="Roles">
/// Names from <see cref="SharedKernel.Security.Roles"/>, for choosing people. What a caller may do is decided by the roles
/// in their token.
/// </param>
/// <param name="Account">Last and with a default: people saved before it was there have none.</param>
public sealed record Person(
    Guid Id,
    Guid OrganizationId,
    string DisplayName,
    string Email,
    IReadOnlyList<string> Roles,
    AccountState Account = AccountState.External
);
