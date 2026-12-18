using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.People.Application.BlockPerson;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.People.Maps;

internal static class MapBlock
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{personId:guid}/block", Handler)
            .WithName("BlockPerson")
            .WithSummary("Stop a person from signing in")
            .WithDescription(
                "Their account is closed and their sessions end; a page that is open stops after 10 minutes at most. "
                    + "Nobody can choose them for anything new. What they did stays."
            )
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
            new BlockPerson(personId, caller.OrganizationId.Value, caller.User.Id),
            ct
        );
        return TypedResults.NoContent();
    }
}
