using System.ComponentModel;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Sales.Application;
using SoftHouse.Sales.Application.ChangeOpportunityStage;
using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Sales.Api.Endpoints.Opportunities.Maps;

internal static class MapChangeStage
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{opportunityId:guid}/stage", Handler)
            .WithName("ChangeOpportunityStage")
            .WithSummary("Move an opportunity to another open stage")
            .WithDescription(
                "By its salesperson or a sales manager. A 409 when it is no longer at the stage given in From."
            )
            .RequireAuthorization(policy => policy.RequireRole(Roles.Sales, Roles.SalesManager))
            .ProducesStandardErrors()
            .Produces<OpportunityStageChanged>();

    private static async Task<IResult> Handler(
        Guid opportunityId,
        AppUserAuthenticated caller,
        ChangeStageRequest request,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<OpportunityStageChanged>(
                request.ToCommand(opportunityId, caller),
                ct
            )
        );

    private sealed record ChangeStageRequest(
        [property: Description("The stage the caller sees now.")] OpportunityStage? From,
        [property: Description("The stage to move to.")] OpportunityStage? To
    )
    {
        public ChangeOpportunityStage ToCommand(Guid opportunityId, AppUserAuthenticated caller) =>
            new(
                opportunityId,
                caller.OrganizationId.Value,
                From,
                To,
                SalesActor.From(caller.User, caller.Roles)
            );
    }
}
