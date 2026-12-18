using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Security;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.Hosting.Auth;

/// <summary>
/// Who is calling and for which organization, read from the checked token. An endpoint takes both from here, never
/// from the request.
/// </summary>
public sealed record AppUserAuthenticated(UserRef User, OrganizationId OrganizationId)
{
    public const string IncompleteTokenMessage =
        "The token does not say who the user is and which organization they belong to.";

    /// <summary>Lets an endpoint take the caller as a parameter; OpenAPI does not list it.</summary>
    public static ValueTask<AppUserAuthenticated> BindAsync(HttpContext context) =>
        ValueTask.FromResult(From(context.User));

    /// <summary>A validly signed token without a user or an organization is a 401, not an empty tenant.</summary>
    public static AppUserAuthenticated From(ClaimsPrincipal principal)
    {
        if (
            !TryReadId(principal, TokenClaims.UserId, out var userId)
            || !TryReadId(principal, TokenClaims.OrganizationId, out var organizationId)
        )
            throw new AuthorizationException(IncompleteTokenMessage);

        return new AppUserAuthenticated(
            new UserRef(userId, principal.FindFirstValue(TokenClaims.Name) ?? ""),
            OrganizationId.From(organizationId)
        );
    }

    private static bool TryReadId(ClaimsPrincipal principal, string claim, out Guid id) =>
        Guid.TryParse(principal.FindFirstValue(claim), out id) && id != Guid.Empty;
}
