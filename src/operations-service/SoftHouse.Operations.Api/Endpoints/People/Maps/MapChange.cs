using System.ComponentModel;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.People.Application.ChangePerson;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.People.Maps;

internal static class MapChange
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPut("/{personId:guid}", Handler)
            .WithName("ChangePerson")
            .WithSummary("Change the name, the e-mail or the roles of a person")
            .WithDescription(
                "All values at once. New roles count from the next token, after 10 minutes at most."
            )
            .RequireAuthorization(policy => policy.RequireRole(Roles.OrganizationAdmin))
            .ProducesStandardErrors()
            .Produces(StatusCodes.Status204NoContent);

    private static async Task<IResult> Handler(
        Guid personId,
        AppUserAuthenticated caller,
        ChangePersonRequest request,
        IMessageBus bus,
        CancellationToken ct
    )
    {
        await bus.InvokeAsync(
            new ChangePerson(
                personId,
                caller.OrganizationId.Value,
                request.DisplayName,
                request.Email,
                request.Roles,
                caller.User.Id
            ),
            ct
        );
        return TypedResults.NoContent();
    }

    private sealed record ChangePersonRequest(
        [property: Description("First and last name.")] string? DisplayName,
        [property: Description("They sign in with it; nobody else in the system may have it.")]
            string? Email,
        [property: Description("All of their roles, at least one.")] IReadOnlyList<string>? Roles
    );
}
