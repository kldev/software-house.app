using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Sales.Application.AddClientContact;
using SoftHouse.Sales.Application.Port;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Sales.Api.Endpoints.Clients.Maps;

internal static class MapAddContact
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{clientId:guid}/contacts", Handler)
            .WithName("AddClientContact")
            .WithSummary("Add a contact person at a client")
            .RequireAuthorization(policy => policy.RequireRole(Roles.Sales, Roles.SalesManager))
            .ProducesStandardErrors()
            .Produces<ContactPerson>(StatusCodes.Status201Created);

    private static async Task<IResult> Handler(
        Guid clientId,
        AppUserAuthenticated caller,
        ContactRequest request,
        IMessageBus bus,
        CancellationToken ct
    )
    {
        var added = await bus.InvokeAsync<ContactPerson>(
            new AddClientContact(
                clientId,
                caller.OrganizationId.Value,
                request.Name,
                request.Email,
                request.Phone
            ),
            ct
        );
        return TypedResults.Created($"{ApiEndpoints.Clients}/{clientId}", added);
    }
}
