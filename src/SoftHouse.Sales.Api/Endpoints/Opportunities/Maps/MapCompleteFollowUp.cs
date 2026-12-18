using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Sales.Application;
using SoftHouse.Sales.Application.CompleteFollowUp;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Sales.Api.Endpoints.Opportunities.Maps;

internal static class MapCompleteFollowUp
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{opportunityId:guid}/follow-ups/{followUpId:guid}/complete", Handler)
            .WithName("CompleteFollowUp")
            .WithSummary("Mark a follow-up as done")
            .WithDescription("Once, and also after the opportunity was closed.")
            .RequireAuthorization(policy => policy.RequireRole(Roles.Sales, Roles.SalesManager))
            .ProducesStandardErrors()
            .Produces<FollowUpCompleted>();

    private static async Task<IResult> Handler(
        Guid opportunityId,
        Guid followUpId,
        AppUserAuthenticated caller,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<FollowUpCompleted>(
                new CompleteFollowUp(
                    opportunityId,
                    caller.OrganizationId.Value,
                    followUpId,
                    SalesActor.From(caller.User, caller.Roles)
                ),
                ct
            )
        );
}
