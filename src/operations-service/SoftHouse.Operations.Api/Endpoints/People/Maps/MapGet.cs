using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.People.Application.Port;
using SoftHouse.People.Documents;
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
            ? TypedResults.Ok(
                new PersonDetails(
                    person.Id,
                    person.DisplayName,
                    person.Email,
                    person.Roles,
                    person.Account
                )
            )
            : throw new NotFoundException("Person", personId);

    // ReSharper disable NotAccessedPositionalProperty.Local - read by the JSON serializer
    private sealed record PersonDetails(
        Guid Id,
        string DisplayName,
        string Email,
        IReadOnlyList<string> Roles,
        AccountState Account
    );
}
