using System.ComponentModel;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Sales.Application;
using SoftHouse.Sales.Application.LoseOpportunity;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Sales.Api.Endpoints.Opportunities.Maps;

internal static class MapLose
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{opportunityId:guid}/lose", Handler)
            .WithName("LoseOpportunity")
            .WithSummary("Close an opportunity as lost")
            .WithDescription("Final: a new chance with the same client is a new opportunity.")
            .RequireAuthorization(policy => policy.RequireRole(Roles.Sales, Roles.SalesManager))
            .ProducesStandardErrors()
            .Produces<OpportunityClosedAsLost>();

    private static async Task<IResult> Handler(
        Guid opportunityId,
        AppUserAuthenticated caller,
        LoseOpportunityRequest request,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<OpportunityClosedAsLost>(
                new LoseOpportunity(
                    opportunityId,
                    caller.OrganizationId.Value,
                    request.Reason,
                    SalesActor.From(caller.User, caller.Roles)
                ),
                ct
            )
        );

    private sealed record LoseOpportunityRequest(
        [property: Description("Why the client did not buy, up to 500 characters.")] string? Reason
    );
}
