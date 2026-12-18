namespace SoftHouse.SharedKernel.Security;

/// <summary>
/// The claim names of a SoftHouse token, as written (no mapping to the long WS-* names): the identity
/// provider writes them, the hosts read them.
/// </summary>
public static class TokenClaims
{
    /// <summary>The user's id (a Guid).</summary>
    public const string UserId = "sub";

    public const string Name = "name";

    public const string Email = "email";

    /// <summary>The organization the user belongs to (a Guid): the tenant of everything they read or change.</summary>
    public const string OrganizationId = "org";

    /// <summary>One claim per role (<see cref="Roles"/>).</summary>
    public const string Role = "role";
}
