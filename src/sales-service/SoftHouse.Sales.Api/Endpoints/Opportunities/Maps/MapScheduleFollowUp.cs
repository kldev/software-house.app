using System.ComponentModel;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Sales.Application;
using SoftHouse.Sales.Application.ScheduleFollowUp;
using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Sales.Api.Endpoints.Opportunities.Maps;

internal static class MapScheduleFollowUp
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{opportunityId:guid}/follow-ups", Handler)
            .WithName("ScheduleFollowUp")
            .WithSummary("Plan a call, a meeting or an e-mail to the client")
            .WithDescription("Only while the opportunity is open.")
            .RequireAuthorization(policy => policy.RequireRole(Roles.Sales, Roles.SalesManager))
            .ProducesStandardErrors()
            .Produces<FollowUpScheduled>(StatusCodes.Status201Created);

    private static async Task<IResult> Handler(
        Guid opportunityId,
        AppUserAuthenticated caller,
        ScheduleFollowUpRequest request,
        IMessageBus bus,
        CancellationToken ct
    )
    {
        var scheduled = await bus.InvokeAsync<FollowUpScheduled>(
            request.ToCommand(opportunityId, caller),
            ct
        );
        return TypedResults.Created($"{ApiEndpoints.Opportunities}/{opportunityId}", scheduled);
    }

    private sealed record ScheduleFollowUpRequest(
        [property: Description("How to get in touch.")] FollowUpKind? Kind,
        [property: Description("When, in the future, with an offset or in UTC.")]
            DateTimeOffset? DueAt,
        [property: Description("What it is about, up to 500 characters.")] string? Note
    )
    {
        public ScheduleFollowUp ToCommand(Guid opportunityId, AppUserAuthenticated caller) =>
            new(
                opportunityId,
                caller.OrganizationId.Value,
                Kind,
                DueAt,
                Note,
                SalesActor.From(caller.User, caller.Roles)
            );
    }
}
