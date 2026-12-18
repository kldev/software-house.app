using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace SoftHouse.Hosting.Auth;

/// <summary>
/// A policy that refuses a signed-in user answers 403 as ProblemDetails, like a <c>ForbiddenException</c> from a
/// handler - the client reads both the same way. A missing or bad token stays a bare 401 with
/// <c>WWW-Authenticate</c>: there is nothing more to tell a caller who is not signed in.
/// </summary>
internal sealed class ForbiddenAsProblemDetails(IProblemDetailsService problemDetails)
    : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult
    )
    {
        if (!authorizeResult.Forbidden)
        {
            await _default.HandleAsync(next, context, policy, authorizeResult);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await problemDetails.WriteAsync(
            new ProblemDetailsContext
            {
                HttpContext = context,
                ProblemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Type = "Forbidden",
                    Title = "Forbidden",
                    Detail = "Your roles do not allow this operation.",
                },
            }
        );
    }
}
