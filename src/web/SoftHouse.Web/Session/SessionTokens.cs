using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace SoftHouse.Web.Session;

/// <summary>
/// The access token of a session, renewed with its refresh token shortly before it ends. A refresh token works once, and
/// using it again ends the session at the provider, so the pages of one session renew it one at a time.
/// </summary>
public sealed class SessionTokens(
    SessionStore store,
    IOptionsMonitor<OpenIdConnectOptions> options,
    TimeProvider time,
    ILogger<SessionTokens> logger
)
{
    private const string AccessToken = OpenIdConnectParameterNames.AccessToken;
    private const string RefreshToken = OpenIdConnectParameterNames.RefreshToken;
    private const string IdToken = OpenIdConnectParameterNames.IdToken;
    private const string ExpiresAt = "expires_at";

    private static readonly TimeSpan RenewBefore = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan WaitForOthers = TimeSpan.FromMilliseconds(100);

    // Shorter than the lock of the store, so nobody else starts while this one is still waiting.
    private static readonly TimeSpan ProviderTimeout = TimeSpan.FromSeconds(10);

    private OpenIdConnectOptions Provider =>
        options.Get(OpenIdConnectDefaults.AuthenticationScheme);

    /// <summary>
    /// For a page of <paramref name="userId"/>: somebody else may have signed in to the same session since it was opened.
    /// </summary>
    /// <exception cref="SessionEndedException">The person has to sign in again.</exception>
    /// <exception cref="HttpRequestException">The provider or the store does not answer.</exception>
    public async Task<string> GetAccessTokenAsync(
        string sessionId,
        string userId,
        CancellationToken ct
    )
    {
        try
        {
            while (true)
            {
                var ticket = await FindAsync(sessionId, userId);
                if (IsFresh(ticket))
                    return ticket.Properties.GetTokenValue(AccessToken)!;

                var owner = Guid.NewGuid().ToString();
                if (!await store.LockAsync(sessionId, owner))
                {
                    await Task.Delay(WaitForOthers, time, ct);
                    continue;
                }

                try
                {
                    // Again, because another page may have renewed it just before the lock.
                    ticket = await FindAsync(sessionId, userId);
                    if (!IsFresh(ticket))
                        // Not with the page's token: a page closed halfway would lose the new refresh token.
                        await RenewAsync(sessionId, ticket);
                    return ticket.Properties.GetTokenValue(AccessToken)!;
                }
                finally
                {
                    await store.UnlockAsync(sessionId, owner);
                }
            }
        }
        catch (Exception exception) when (SessionStore.IsUnavailable(exception))
        {
            throw new HttpRequestException("The sessions cannot be read.", exception);
        }
    }

    /// <summary>
    /// Ends all sessions of a person, here and at the provider. Otherwise the provider would sign the other browsers in
    /// again without asking for the password.
    /// </summary>
    public async Task EndAllAsync(string userId, CancellationToken ct)
    {
        foreach (var id in await store.ListAsync(userId))
        {
            var ticket = await store.FindAsync(id);
            if (ticket is null || SessionStore.UserId(ticket) != userId)
                continue;

            await store.RemoveAsync(id);
            await EndAtProviderAsync(ticket, ct);
        }
    }

    private async Task<AuthenticationTicket> FindAsync(string sessionId, string userId)
    {
        var ticket = await store.FindAsync(sessionId);
        return ticket is not null && SessionStore.UserId(ticket) == userId
            ? ticket
            : throw new SessionEndedException();
    }

    private bool IsFresh(AuthenticationTicket ticket) =>
        DateTimeOffset.TryParse(
            ticket.Properties.GetTokenValue(ExpiresAt),
            CultureInfo.InvariantCulture,
            out var expiresAt
        )
        && expiresAt - RenewBefore > time.GetUtcNow();

    private async Task RenewAsync(string sessionId, AuthenticationTicket ticket)
    {
        if (ticket.Properties.GetTokenValue(RefreshToken) is not { Length: > 0 } refreshToken)
        {
            await store.RemoveAsync(sessionId);
            throw new SessionEndedException();
        }

        using var timeout = new CancellationTokenSource(ProviderTimeout);
        var provider = await Provider.ConfigurationManager!.GetConfigurationAsync(timeout.Token);
        using var response = await PostAsync(
            provider.TokenEndpoint,
            new Dictionary<string, string>
            {
                [OpenIdConnectParameterNames.GrantType] = OpenIdConnectGrantTypes.RefreshToken,
                [RefreshToken] = refreshToken,
            },
            timeout.Token
        );

        // 400: the refresh token has ended, was revoked or was used before. Anything else may pass with time.
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            logger.LogInformation("The provider does not renew the session any more");
            await store.RemoveAsync(sessionId);
            throw new SessionEndedException();
        }
        response.EnsureSuccessStatusCode();

        var answer = new OpenIdConnectMessage(
            await response.Content.ReadAsStringAsync(timeout.Token)
        );
        var seconds = int.Parse(answer.ExpiresIn, CultureInfo.InvariantCulture);
        ticket.Properties.StoreTokens([
            new AuthenticationToken { Name = AccessToken, Value = answer.AccessToken },
            // A provider that does not exchange refresh tokens sends none.
            new AuthenticationToken
            {
                Name = RefreshToken,
                Value = answer.RefreshToken ?? refreshToken,
            },
            new AuthenticationToken
            {
                Name = IdToken,
                Value = answer.IdToken ?? ticket.Properties.GetTokenValue(IdToken) ?? "",
            },
            new AuthenticationToken
            {
                Name = ExpiresAt,
                Value = time.GetUtcNow()
                    .AddSeconds(seconds)
                    .ToString("o", CultureInfo.InvariantCulture),
            },
        ]);
        if (!await store.UpdateAsync(sessionId, ticket))
            throw new SessionEndedException();
    }

    private async Task EndAtProviderAsync(AuthenticationTicket ticket, CancellationToken ct)
    {
        if (ticket.Properties.GetTokenValue(RefreshToken) is not { Length: > 0 } refreshToken)
            return;

        try
        {
            var provider = await Provider.ConfigurationManager!.GetConfigurationAsync(ct);
            // Keycloak's way without a browser: the refresh token says which session to end.
            using var response = await PostAsync(
                provider.EndSessionEndpoint,
                new Dictionary<string, string> { [RefreshToken] = refreshToken },
                ct
            );
            response.EnsureSuccessStatusCode();
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "A session ended here but not at the provider");
        }
    }

    private Task<HttpResponseMessage> PostAsync(
        string address,
        Dictionary<string, string> form,
        CancellationToken ct
    )
    {
        form[OpenIdConnectParameterNames.ClientId] = Provider.ClientId!;
        form[OpenIdConnectParameterNames.ClientSecret] = Provider.ClientSecret!;
        return Provider.Backchannel.PostAsync(address, new FormUrlEncodedContent(form), ct);
    }
}
