using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.People.Application.Port;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.Operations.Api.Endpoints.People.Maps;

internal static class MapGet
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapGet("/{personId:guid}", Handler)
            .WithName("GetPerson")
            .WithSummary("One person with their e-mail and the state of their account")
            .RequireAuthorization(policy => policy.RequireRole(Roles.OrganizationAdmin))
            .ProducesStandardErrors()
            .Produces<PersonDetails>();

    private static async Task<IResult> Handler(
        Guid personId,
        AppUserAuthenticated caller,
        IPeopleQueries people,
        CancellationToken ct
    ) =>
        await people.GetAsync(personId, caller.OrganizationId, ct) is { } person
            ? TypedResults.Ok(PersonDetails.Of(person))
            : throw new NotFoundException("Person", personId);
}
