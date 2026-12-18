using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Sales.Application;
using SoftHouse.Sales.Application.WinOpportunity;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Sales.Api.Endpoints.Opportunities.Maps;

internal static class MapWin
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{opportunityId:guid}/win", Handler)
            .WithName("WinOpportunity")
            .WithSummary("Close an opportunity as won")
            .WithDescription(
                "Needs an accepted offer. Final: nothing about the opportunity can change afterwards."
            )
            .RequireAuthorization(policy => policy.RequireRole(Roles.Sales, Roles.SalesManager))
            .ProducesStandardErrors()
            .Produces<OpportunityClosedAsWon>();

    private static async Task<IResult> Handler(
        Guid opportunityId,
        AppUserAuthenticated caller,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<OpportunityClosedAsWon>(
                new WinOpportunity(
                    opportunityId,
                    caller.OrganizationId.Value,
                    SalesActor.From(caller.User, caller.Roles)
                ),
                ct
            )
        );
}
