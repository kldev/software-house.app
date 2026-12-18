using System.ComponentModel;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.People.Application.AddPerson;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.People.Maps;

internal static class MapAdd
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("", Handler)
            .WithName("AddPerson")
            .WithSummary("Add a person to the organization")
            .WithDescription(
                "Their account is opened a moment later. To let them sign in, set a temporary password then."
            )
            .RequireAuthorization(policy => policy.RequireRole(Roles.OrganizationAdmin))
            .ProducesStandardErrors()
            .Produces<PersonAdded>(StatusCodes.Status201Created);

    private static async Task<IResult> Handler(
        AppUserAuthenticated caller,
        AddPersonRequest request,
        IMessageBus bus,
        CancellationToken ct
    )
    {
        var personId = Guid.CreateVersion7();
        await bus.InvokeAsync(
            new AddPerson(
                personId,
                caller.OrganizationId.Value,
                request.DisplayName,
                request.Email,
                request.Roles,
                OpenAccount: true
            ),
            ct
        );
        return TypedResults.Created($"{ApiEndpoints.People}/{personId}", new PersonAdded(personId));
    }

    private sealed record AddPersonRequest(
        [property: Description("First and last name.")] string? DisplayName,
        [property: Description("They sign in with it; nobody else in the system may have it.")]
            string? Email,
        [property: Description("At least one.")] IReadOnlyList<string>? Roles
    );

    // ReSharper disable once NotAccessedPositionalProperty.Local - read by the JSON serializer
    private sealed record PersonAdded(Guid PersonId);
}
