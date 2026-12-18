using Microsoft.AspNetCore.Mvc;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.People.Application.SetTemporaryPassword;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.People.Maps;

internal static class MapSetTemporaryPassword
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{personId:guid}/temporary-password", Handler)
            .WithName("SetTemporaryPassword")
            .WithSummary("Give a person a password for one sign-in")
            .WithDescription(
                "It is in the answer and nowhere else; they choose their own when they sign in. Their sessions end."
            )
            .RequireAuthorization(policy => policy.RequireRole(Roles.OrganizationAdmin))
            .ProducesStandardErrors()
            .Produces<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)
            .Produces<TemporaryPassword>();

    private static async Task<IResult> Handler(
        Guid personId,
        AppUserAuthenticated caller,
        HttpResponse response,
        IMessageBus bus,
        CancellationToken ct
    )
    {
        var password = await bus.InvokeAsync<TemporaryPassword>(
            new SetTemporaryPassword(personId, caller.OrganizationId.Value),
            ct
        );
        response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(password);
    }
}
