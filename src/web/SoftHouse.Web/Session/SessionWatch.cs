using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.Extensions.Options;

namespace SoftHouse.Web.Session;

/// <summary>
/// An open page makes no requests that would show that its session is gone, so it asks from time to time. Signed out in
/// one tab, the others follow.
/// </summary>
public sealed class SessionWatch(
    SessionStore store,
    IOptions<LoginSettings> settings,
    ILoggerFactory loggerFactory
) : RevalidatingServerAuthenticationStateProvider(loggerFactory)
{
    private readonly ILogger _logger = loggerFactory.CreateLogger<SessionWatch>();

    protected override TimeSpan RevalidationInterval => settings.Value.CheckInterval;

    protected override async Task<bool> ValidateAuthenticationStateAsync(
        AuthenticationState authenticationState,
        CancellationToken cancellationToken
    )
    {
        var user = authenticationState.User;
        if (user.FindFirstValue(SessionClaims.SessionId) is not { } sessionId)
            return false;

        try
        {
            return await store.FindAsync(sessionId) is { } ticket
                && SessionStore.UserId(ticket) == user.FindFirstValue(SessionClaims.UserId);
        }
        catch (Exception exception) when (SessionStore.IsUnavailable(exception))
        {
            // A short break of Redis signs nobody out; without it the page gets no token anyway.
            _logger.LogWarning(exception, "The session could not be checked");
            return true;
        }
    }
}
