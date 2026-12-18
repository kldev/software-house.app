namespace SoftHouse.People.Application.BlockPerson;

/// <summary>The person can no longer sign in or be chosen for anything new. What they did stays.</summary>
/// <param name="BlockedBy">Who asks, from the token.</param>
public sealed record BlockPerson(Guid PersonId, Guid OrganizationId, Guid BlockedBy);
