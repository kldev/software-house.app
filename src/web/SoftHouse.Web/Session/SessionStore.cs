using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace SoftHouse.Web.Session;

/// <summary>
/// The sessions, in Redis: who is signed in and their tokens. The browser gets only the id of a session, inside the
/// encrypted cookie. What is stored is encrypted as well, so reading Redis gives nobody a token.
/// </summary>
public sealed class SessionStore(
    IConnectionMultiplexer redis,
    IDataProtectionProvider protection,
    IOptions<LoginSettings> settings,
    TimeProvider time,
    ILogger<SessionStore> logger
) : ITicketStore
{
    // Longer than a refresh may take: the lock must not run out while its owner waits for the provider.
    private static readonly TimeSpan LockTime = TimeSpan.FromSeconds(30);

    private readonly IDataProtector _protector = protection.CreateProtector(
        "SoftHouse.Web.Session"
    );

    private IDatabase Database => redis.GetDatabase();

    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var id = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        await RenewAsync(id, ticket);
        return id;
    }

    public async Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        var identity = ticket.Principal.Identities.First();
        foreach (var old in identity.FindAll(SessionClaims.SessionId).ToList())
            identity.RemoveClaim(old);
        identity.AddClaim(new Claim(SessionClaims.SessionId, key));

        await WriteAsync(key, ticket, When.Always);
        if (UserId(ticket) is { } userId)
        {
            await Database.SetAddAsync(UserKey(userId), key);
            await Database.KeyExpireAsync(UserKey(userId), settings.Value.Lifetime);
        }
    }

    /// <summary>Without Redis nobody is signed in, but the page that says something is wrong can still be shown.</summary>
    public async Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        try
        {
            return await FindAsync(key);
        }
        catch (Exception exception) when (IsUnavailable(exception))
        {
            logger.LogError(exception, "The session could not be read");
            return null;
        }
    }

    public Task RemoveAsync(string key) => Database.KeyDeleteAsync(SessionKey(key));

    /// <summary>Null when the session has ended.</summary>
    public async Task<AuthenticationTicket?> FindAsync(string id)
    {
        byte[]? stored = await Database.StringGetAsync(SessionKey(id));
        if (stored is null)
            return null;

        try
        {
            return TicketSerializer.Default.Deserialize(_protector.Unprotect(stored));
        }
        catch (CryptographicException exception)
        {
            logger.LogWarning(
                exception,
                "A session was encrypted with keys this web does not have"
            );
            return null;
        }
    }

    /// <summary>False when the session ended in the meantime: a late refresh must not bring it back.</summary>
    public Task<bool> UpdateAsync(string id, AuthenticationTicket ticket) =>
        WriteAsync(id, ticket, When.Exists);

    /// <summary>The sessions of a person in all their browsers. Some of them may have ended already.</summary>
    public async Task<IReadOnlyList<string>> ListAsync(string userId) =>
        [.. (await Database.SetMembersAsync(UserKey(userId))).Select(id => id.ToString())];

    public static string? UserId(AuthenticationTicket ticket) =>
        ticket.Principal.FindFirstValue(SessionClaims.UserId);

    public static bool IsUnavailable(Exception exception) =>
        exception is RedisException or RedisTimeoutException;

    /// <summary>Only one refresh of a session at a time, in all instances of the web.</summary>
    public Task<bool> LockAsync(string id, string owner) =>
        Database.LockTakeAsync(LockKey(id), owner, LockTime);

    public Task UnlockAsync(string id, string owner) =>
        Database.LockReleaseAsync(LockKey(id), owner);

    private async Task<bool> WriteAsync(string id, AuthenticationTicket ticket, When when)
    {
        var left = ticket.Properties.ExpiresUtc - time.GetUtcNow() ?? settings.Value.Lifetime;
        var expiry = left < settings.Value.IdleTimeout ? left : settings.Value.IdleTimeout;
        if (expiry <= TimeSpan.Zero)
            return false;

        return await Database.StringSetAsync(
            SessionKey(id),
            _protector.Protect(TicketSerializer.Default.Serialize(ticket)),
            expiry,
            when: when
        );
    }

    private static RedisKey SessionKey(string id) => $"softhouse:session:{id}";

    private static RedisKey LockKey(string id) => $"softhouse:session-lock:{id}";

    private static RedisKey UserKey(string userId) => $"softhouse:user-sessions:{userId}";
}
