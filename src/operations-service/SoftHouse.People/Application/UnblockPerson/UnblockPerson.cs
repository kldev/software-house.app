namespace SoftHouse.People.Application.UnblockPerson;

/// <summary>The person can sign in again, with the password and the roles they had.</summary>
/// <param name="UnblockedBy">Who asks, from the token.</param>
public sealed record UnblockPerson(Guid PersonId, Guid OrganizationId, Guid UnblockedBy);
