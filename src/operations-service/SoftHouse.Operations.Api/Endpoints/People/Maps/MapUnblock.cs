using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.People.Application.UnblockPerson;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.People.Maps;

internal static class MapUnblock
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{personId:guid}/unblock", Handler)
            .WithName("UnblockPerson")
            .WithSummary("Let a blocked person sign in again")
            .WithDescription("With the password and the roles they had.")
            .RequireAuthorization(policy => policy.RequireRole(Roles.OrganizationAdmin))
            .ProducesStandardErrors()
            .Produces(StatusCodes.Status204NoContent);

    private static async Task<IResult> Handler(
        Guid personId,
        AppUserAuthenticated caller,
        IMessageBus bus,
        CancellationToken ct
    )
    {
        await bus.InvokeAsync(
            new UnblockPerson(personId, caller.OrganizationId.Value, caller.User.Id),
            ct
        );
        return TypedResults.NoContent();
    }
}
