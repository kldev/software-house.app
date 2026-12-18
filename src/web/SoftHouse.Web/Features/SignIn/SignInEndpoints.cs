using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Mvc;
using SoftHouse.Web.Session;

namespace SoftHouse.Web.Features.SignIn;

/// <summary>
/// The ways to the identity provider and back. Ordinary requests, because an interactive page has no response to put a
/// cookie or a redirect in.
/// </summary>
public static class SignInEndpoints
{
    public const string SignInPath = "/auth/sign-in";
    public const string SignOutPath = "/auth/sign-out";
    public const string SignOutEverywherePath = "/auth/sign-out-everywhere";
    public const string FailedPath = "/sign-in-failed";

    /// <summary>
    /// Where the provider sends the browser back after signing in. ASP.NET Core answers it, not an endpoint of ours. The
    /// provider accepts only addresses it knows, so a change belongs in its settings too (the realm file).
    /// </summary>
    public const string CallbackPath = "/signin-oidc";

    /// <summary>The same after signing out.</summary>
    public const string SignedOutCallbackPath = "/signout-callback-oidc";

    /// <summary>In the properties of a sign-in: the provider asks for the password even if it knows the person.</summary>
    public const string AskAgain = "ask_again";

    public static void MapSignIn(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(SignInPath, SignIn).AllowAnonymous();
        endpoints.MapPost(SignOutPath, SignOut);
        endpoints.MapPost(SignOutEverywherePath, SignOutEverywhereAsync);
    }

    /// <summary>
    /// To the sign-in page and back to where the person is now. With <paramref name="again"/> it asks for the password
    /// also when the provider knows the person: otherwise a token that the API keeps refusing would send the page there
    /// and back without end.
    /// </summary>
    public static void ToSignIn(this NavigationManager navigation, bool again = false)
    {
        var here = "/" + navigation.ToBaseRelativePath(navigation.Uri);
        navigation.NavigateTo(
            $"{SignInPath}?returnUrl={Uri.EscapeDataString(here)}{(again ? "&again=true" : "")}",
            forceLoad: true
        );
    }

    /// <summary>Only a path of this application: anything else would send a person to a page of somebody else.</summary>
    public static string LocalPath(string? returnUrl) =>
        returnUrl is ['/', ..] and not ['/', '/' or '\\', ..] && !returnUrl.Any(char.IsControl)
            ? returnUrl
            : "/";

    private static IResult SignIn(string? returnUrl, bool again = false)
    {
        var properties = new AuthenticationProperties { RedirectUri = LocalPath(returnUrl) };
        if (again)
            properties.Items[AskAgain] = "true";
        return TypedResults.Challenge(properties, [OpenIdConnectDefaults.AuthenticationScheme]);
    }

    // A form, although nothing in it is read: reading it checks the antiforgery token.
    private static IResult SignOut([FromForm] string? reason) => SignOutHere();

    private static async Task<IResult> SignOutEverywhereAsync(
        [FromForm] string? reason,
        ClaimsPrincipal user,
        SessionTokens tokens,
        CancellationToken ct
    )
    {
        if (user.FindFirstValue(SessionClaims.UserId) is { } userId)
            await tokens.EndAllAsync(userId, ct);
        return SignOutHere();
    }

    /// <summary>Removes the session and the cookie, then ends the session at the provider too.</summary>
    private static IResult SignOutHere() =>
        TypedResults.SignOut(
            new AuthenticationProperties { RedirectUri = "/" },
            [
                CookieAuthenticationDefaults.AuthenticationScheme,
                OpenIdConnectDefaults.AuthenticationScheme,
            ]
        );
}
