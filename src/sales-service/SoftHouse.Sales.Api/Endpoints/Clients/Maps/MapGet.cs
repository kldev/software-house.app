using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Sales.Application.Port;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.Sales.Api.Endpoints.Clients.Maps;

internal static class MapGet
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapGet("/{clientId:guid}", Handler)
            .WithName("GetClient")
            .WithSummary("One client with its contact people")
            .WithDescription("Only for sales: it holds e-mail addresses and phone numbers.")
            .RequireAuthorization(policy => policy.RequireRole(Roles.Sales, Roles.SalesManager))
            .ProducesStandardErrors()
            .Produces<ClientDetails>();

    private static async Task<IResult> Handler(
        Guid clientId,
        AppUserAuthenticated caller,
        IClientQueries clients,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await clients.GetAsync(clientId, caller.OrganizationId, ct)
                ?? throw new NotFoundException("Client", clientId)
        );
}
