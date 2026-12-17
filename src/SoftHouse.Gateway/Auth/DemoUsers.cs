namespace SoftHouse.Gateway.Auth;

/// <summary>A fictional person the demo token can be issued for. No passwords: this is a demo login.</summary>
public sealed class DemoUser
{
    public Guid Id { get; set; }

    /// <summary>What the caller asks for: <c>{ "userName": "sam" }</c>.</summary>
    public string UserName { get; set; } = "";

    public string DisplayName { get; set; } = "";

    public string Email { get; set; } = "";

    public string[] Roles { get; set; } = [];
}

public sealed class DemoUsersSettings
{
    public const string SectionName = "DemoUsers";

    /// <summary>
    /// Off by default: the endpoint exists only where it is switched on (Development and the compose stack), so a
    /// deployment that forgets the setting has no way to mint tokens.
    /// </summary>
    public bool TokenEndpointEnabled { get; set; }

    public List<DemoUser> Users { get; set; } = [];
}
