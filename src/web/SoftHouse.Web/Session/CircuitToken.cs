using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Kiota.Abstractions.Authentication;

namespace SoftHouse.Web.Session;

/// <summary>The access token for the calls of one open page, taken from its session for every call.</summary>
public sealed class CircuitToken(AuthenticationStateProvider authentication, SessionTokens tokens)
    : IAccessTokenProvider
{
    public AllowedHostsValidator AllowedHostsValidator { get; } = new();

    public async Task<string> GetAuthorizationTokenAsync(
        Uri uri,
        Dictionary<string, object>? additionalAuthenticationContext = null,
        CancellationToken cancellationToken = default
    )
    {
#pragma warning disable BL0013 // read again for every call, so there is no change to miss
        var user = (await authentication.GetAuthenticationStateAsync()).User;
#pragma warning restore BL0013
        return
            user.FindFirstValue(SessionClaims.SessionId) is { } sessionId
            && user.FindFirstValue(SessionClaims.UserId) is { } userId
            ? await tokens.GetAccessTokenAsync(sessionId, userId, cancellationToken)
            : throw new SessionEndedException();
    }
}
