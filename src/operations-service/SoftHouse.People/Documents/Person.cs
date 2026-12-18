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
/// <param name="Account">With a default, as everything after it: people saved before it was there have none.</param>
/// <param name="IsBlocked">
/// They left, or may not sign in for now. The person stays, because hours, projects and opportunities name them.
/// </param>
public sealed record Person(
    Guid Id,
    Guid OrganizationId,
    string DisplayName,
    string Email,
    IReadOnlyList<string> Roles,
    AccountState Account = AccountState.External,
    bool IsBlocked = false
);
