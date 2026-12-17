namespace SoftHouse.SharedKernel.Security;

/// <summary>
/// The claim names of a SoftHouse token, as written (no mapping to the long WS-* names): the gateway signs them,
/// the hosts read them.
/// </summary>
public static class TokenClaims
{
    /// <summary>The user's id (a Guid).</summary>
    public const string UserId = "sub";

    public const string Name = "name";

    public const string Email = "email";

    /// <summary>One claim per role (<see cref="Roles"/>).</summary>
    public const string Role = "role";
}
