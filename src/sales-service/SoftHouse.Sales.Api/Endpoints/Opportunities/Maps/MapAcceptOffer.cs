using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Sales.Application;
using SoftHouse.Sales.Application.AcceptOffer;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Sales.Api.Endpoints.Opportunities.Maps;

internal static class MapAcceptOffer
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{opportunityId:guid}/offers/{version:int}/accept", Handler)
            .WithName("AcceptOffer")
            .WithSummary("Record that the client accepted the offer")
            .WithDescription("Only the latest version, and only once.")
            .RequireAuthorization(policy => policy.RequireRole(Roles.Sales, Roles.SalesManager))
            .ProducesStandardErrors()
            .Produces<OfferAccepted>();

    private static async Task<IResult> Handler(
        Guid opportunityId,
        int version,
        AppUserAuthenticated caller,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<OfferAccepted>(
                new AcceptOffer(
                    opportunityId,
                    caller.OrganizationId.Value,
                    version,
                    SalesActor.From(caller.User, caller.Roles)
                ),
                ct
            )
        );
}
