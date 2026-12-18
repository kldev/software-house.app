using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Kiota.Abstractions.Authentication;

namespace SoftHouse.Web.Api;

/// <summary>
/// The access token of the signed-in person. It is a claim of the session cookie, which is encrypted and not readable
/// by scripts, so it never reaches the browser in a readable form.
/// </summary>
public sealed class SessionToken(AuthenticationStateProvider authentication) : IAccessTokenProvider
{
    public const string ClaimType = "access_token";

    public AllowedHostsValidator AllowedHostsValidator { get; } = new();

    public async Task<string> GetAuthorizationTokenAsync(
        Uri uri,
        Dictionary<string, object>? additionalAuthenticationContext = null,
        CancellationToken cancellationToken = default
    )
    {
#pragma warning disable BL0013 // read again for every call, so there is no change to miss
        var state = await authentication.GetAuthenticationStateAsync();
#pragma warning restore BL0013
        return state.User.FindFirst(ClaimType)?.Value ?? "";
    }
}
