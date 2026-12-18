namespace SoftHouse.Web.Session;

/// <summary>The claims of the signed-in person, named as in the tokens. The tokens themselves are not among them.</summary>
public static class SessionClaims
{
    public const string UserId = "sub";

    public const string Name = "name";

    public const string Role = "role";

    /// <summary>Which session a page belongs to. Added by the <see cref="SessionStore"/>, not by the provider.</summary>
    public const string SessionId = "softhouse_session";
}
