using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Sales.Application.ChangeClientContact;
using SoftHouse.Sales.Application.Port;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Sales.Api.Endpoints.Clients.Maps;

internal static class MapChangeContact
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPut("/{clientId:guid}/contacts/{contactId:guid}", Handler)
            .WithName("ChangeClientContact")
            .WithSummary("Replace what is known about a contact person")
            .WithDescription("The earlier name, address and number are not kept anywhere.")
            .RequireAuthorization(policy => policy.RequireRole(Roles.Sales, Roles.SalesManager))
            .ProducesStandardErrors()
            .Produces<ContactPerson>();

    private static async Task<IResult> Handler(
        Guid clientId,
        Guid contactId,
        AppUserAuthenticated caller,
        ContactRequest request,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<ContactPerson>(
                new ChangeClientContact(
                    clientId,
                    contactId,
                    caller.OrganizationId.Value,
                    request.Name,
                    request.Email,
                    request.Phone
                ),
                ct
            )
        );
}
