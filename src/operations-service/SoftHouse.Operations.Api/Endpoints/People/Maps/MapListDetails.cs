using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.People.Application.Port;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.Operations.Api.Endpoints.People.Maps;

internal static class MapListDetails
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapGet("/details", Handler)
            .WithName("ListPeopleDetails")
            .WithSummary(
                "The people of the organization with their e-mail and the state of their account"
            )
            .WithDescription("For an administrator. Everybody at once, by name.")
            .RequireAuthorization(policy => policy.RequireRole(Roles.OrganizationAdmin))
            .ProducesStandardErrors()
            .Produces<IReadOnlyList<PersonDetails>>();

    private static async Task<IResult> Handler(
        AppUserAuthenticated caller,
        IPeopleQueries people,
        CancellationToken ct
    )
    {
        var found = await people.ListAsync(caller.OrganizationId, ct);
        return TypedResults.Ok<IReadOnlyList<PersonDetails>>([.. found.Select(PersonDetails.Of)]);
    }
}
