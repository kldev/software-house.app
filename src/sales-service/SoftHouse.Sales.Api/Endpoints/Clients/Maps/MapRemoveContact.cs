using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Sales.Application.RemoveClientContact;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Sales.Api.Endpoints.Clients.Maps;

internal static class MapRemoveContact
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapDelete("/{clientId:guid}/contacts/{contactId:guid}", Handler)
            .WithName("RemoveClientContact")
            .WithSummary("Remove a contact person for good")
            .WithDescription("Opportunities that had them are left without a contact person.")
            .RequireAuthorization(policy => policy.RequireRole(Roles.Sales, Roles.SalesManager))
            .ProducesStandardErrors()
            .Produces(StatusCodes.Status204NoContent);

    private static async Task<IResult> Handler(
        Guid clientId,
        Guid contactId,
        AppUserAuthenticated caller,
        IMessageBus bus,
        CancellationToken ct
    )
    {
        await bus.InvokeAsync(
            new RemoveClientContact(clientId, contactId, caller.OrganizationId.Value),
            ct
        );
        return TypedResults.NoContent();
    }
}
