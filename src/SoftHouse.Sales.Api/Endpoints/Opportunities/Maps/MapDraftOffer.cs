using System.ComponentModel;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Sales.Application;
using SoftHouse.Sales.Application.DraftOffer;
using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.Sales.Events;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Sales.Api.Endpoints.Opportunities.Maps;

internal static class MapDraftOffer
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{opportunityId:guid}/offers", Handler)
            .WithName("DraftOffer")
            .WithSummary("Draft the next version of the offer")
            .WithDescription(
                "Every change is a new, complete version; earlier ones stay readable. Not possible once a version is "
                    + "accepted. A 409 when PreviousVersion is no longer the latest."
            )
            .RequireAuthorization(policy => policy.RequireRole(Roles.Sales, Roles.SalesManager))
            .ProducesStandardErrors()
            .Produces<OfferDrafted>(StatusCodes.Status201Created);

    private static async Task<IResult> Handler(
        Guid opportunityId,
        AppUserAuthenticated caller,
        DraftOfferRequest request,
        IMessageBus bus,
        CancellationToken ct
    )
    {
        var drafted = await bus.InvokeAsync<OfferDrafted>(
            request.ToCommand(opportunityId, caller),
            ct
        );
        return TypedResults.Created($"{ApiEndpoints.Opportunities}/{opportunityId}", drafted);
    }

    private sealed record DraftOfferRequest(
        [property: Description("How the client pays.")] PricingModel? PricingModel,
        [property: Description(
            "Hours per work type, each type once. With an hourly rate for time and materials, without for a fixed price."
        )]
            IReadOnlyList<OfferLineInput?>? Lines,
        [property: Description("EUR or PLN.")] Currency? Currency,
        [property: Description("The whole price; only for a fixed price.")]
            decimal? FixedAmount = null,
        [property: Description("The latest version the caller has seen; leave out for the first.")]
            int? PreviousVersion = null
    )
    {
        public DraftOffer ToCommand(Guid opportunityId, AppUserAuthenticated caller) =>
            new(
                opportunityId,
                caller.OrganizationId.Value,
                PreviousVersion,
                PricingModel,
                Lines,
                FixedAmount,
                Currency,
                SalesActor.From(caller.User, caller.Roles)
            );
    }
}
