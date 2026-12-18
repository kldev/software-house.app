using System.ComponentModel;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Sales.Application;
using SoftHouse.Sales.Application.OpenOpportunity;
using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Sales.Api.Endpoints.Opportunities.Maps;

internal static class MapOpen
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("", Handler)
            .WithName("OpenOpportunity")
            .WithSummary("Open an opportunity for a client")
            .WithDescription("It starts as a Lead and belongs to the caller.")
            .RequireAuthorization(policy => policy.RequireRole(Roles.Sales, Roles.SalesManager))
            .ProducesStandardErrors()
            .Produces<OpportunityOpened>(StatusCodes.Status201Created);

    private static async Task<IResult> Handler(
        AppUserAuthenticated caller,
        OpenOpportunityRequest request,
        IMessageBus bus,
        CancellationToken ct
    )
    {
        var opened = await bus.InvokeAsync<OpportunityOpened>(request.ToCommand(caller), ct);
        // No Location: there is no endpoint for a single opportunity yet.
        return TypedResults.Created((string?)null, opened);
    }

    private sealed record OpenOpportunityRequest(
        [property: Description("What is being sold, up to 200 characters.")] string? Title,
        [property: Description("A client of the caller's organization.")] Guid ClientId,
        [property: Description("What the client would buy.")] ServiceKind? ServiceKind,
        [property: Description("Expected worth, positive, up to two decimal places.")]
            decimal? EstimatedValue,
        [property: Description("Three-letter currency code, such as EUR.")] string? Currency,
        [property: Description("When the work could start, when known.")]
            DateOnly? PlannedStart = null
    )
    {
        public OpenOpportunity ToCommand(AppUserAuthenticated caller) =>
            new(
                caller.OrganizationId.Value,
                Title,
                ClientId,
                ServiceKind,
                EstimatedValue,
                Currency,
                PlannedStart,
                SalesActor.From(caller.User, caller.Roles)
            );
    }
}
