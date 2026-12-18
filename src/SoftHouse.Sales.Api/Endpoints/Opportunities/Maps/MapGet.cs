using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Projections;
using SoftHouse.SharedKernel.Exceptions;

namespace SoftHouse.Sales.Api.Endpoints.Opportunities.Maps;

internal static class MapGet
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapGet("/{opportunityId:guid}", Handler)
            .WithName("GetOpportunity")
            .WithSummary("One opportunity with every version of its offer and its follow-ups")
            .ProducesStandardErrors()
            .Produces<OpportunityDetails>();

    private static async Task<IResult> Handler(
        Guid opportunityId,
        AppUserAuthenticated caller,
        IOpportunityQueries opportunities,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await opportunities.GetAsync(opportunityId, caller.OrganizationId, ct)
                ?? throw new NotFoundException("Opportunity", opportunityId)
        );
}
