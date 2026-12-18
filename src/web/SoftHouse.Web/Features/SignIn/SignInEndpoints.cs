using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using SoftHouse.ApiClient.Gateway;
using SoftHouse.ApiClient.Gateway.Models;
using SoftHouse.Web.Api;

namespace SoftHouse.Web.Features.SignIn;

/// <summary>
/// The two steps that set or remove the cookie: plain form posts, because an interactive page has no response to put a
/// cookie in.
/// </summary>
public static class SignInEndpoints
{
    public const string PagePath = "/sign-in";
    public const string SignOutPath = "/auth/sign-out";
    public const string PostPath = "/auth/sign-in";

    public static void MapSignIn(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost(PostPath, SignInAsync).AllowAnonymous();
        endpoints.MapPost(SignOutPath, SignOutAsync);
    }

    /// <summary>Only a path of this application: anything else would send a person to a page of somebody else.</summary>
    private static string LocalPath(string? returnUrl) =>
        returnUrl is ['/', ..] and not ['/', '/' or '\\', ..] && !returnUrl.Any(char.IsControl)
            ? returnUrl
            : "/";

    private static async Task<IResult> SignInAsync(
        [FromForm] string userName,
        [FromForm] string? returnUrl,
        HttpContext context,
        GatewayClient gateway,
        TimeProvider time,
        CancellationToken ct
    )
    {
        TokenResponse? token;
        try
        {
            token = await gateway.Api.Auth.Token.PostAsync(
                new TokenRequest { UserName = userName },
                cancellationToken: ct
            );
        }
        catch (Exception exception) when (ApiErrors.IsFailedCall(exception))
        {
            return TypedResults.LocalRedirect($"{PagePath}?failed=true");
        }

        if (token is not { AccessToken: { } accessToken, User: { Id: { } id } user })
            return TypedResults.LocalRedirect($"{PagePath}?failed=true");

        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, id.ToString()),
                new Claim(ClaimTypes.Name, user.DisplayName ?? userName),
                new Claim(SessionToken.ClaimType, accessToken),
                .. (user.Roles ?? []).Select(role => new Claim(ClaimTypes.Role, role)),
            ],
            CookieAuthenticationDefaults.AuthenticationScheme
        );
        await context.SignInAsync(
            new ClaimsPrincipal(identity),
            new AuthenticationProperties
            {
                IsPersistent = true,
                ExpiresUtc = time.GetUtcNow().AddSeconds(token.ExpiresIn ?? 0),
            }
        );
        return TypedResults.LocalRedirect(LocalPath(returnUrl));
    }

    // The form on purpose: reading it checks the antiforgery token.
    private static async Task<IResult> SignOutAsync(
        [FromForm] string? returnUrl,
        HttpContext context
    )
    {
        await context.SignOutAsync();
        return TypedResults.LocalRedirect(
            returnUrl is null ? PagePath : $"{PagePath}?returnUrl={Uri.EscapeDataString(returnUrl)}"
        );
    }
}
