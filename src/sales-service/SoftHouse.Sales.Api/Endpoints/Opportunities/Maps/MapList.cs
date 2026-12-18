using System.ComponentModel;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Domain;
using SoftHouse.SharedKernel.Paging;

namespace SoftHouse.Sales.Api.Endpoints.Opportunities.Maps;

internal static class MapList
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapGet("", Handler)
            .WithName("ListOpportunities")
            .WithSummary("List the organization's opportunities, newest first")
            .WithDescription("A change made a moment ago may appear with a short delay.")
            .ProducesStandardErrors()
            .Produces<Slice<OpportunityListItem>>();

    private static async Task<IResult> Handler(
        AppUserAuthenticated caller,
        IOpportunityQueries opportunities,
        CancellationToken ct,
        [Description("A part of the title or of the client's name, in any letter case.")]
            string? search = null,
        [Description("Only at this stage.")] OpportunityStage? stage = null,
        [Description("Only led by this person.")] Guid? salespersonId = null,
        [Description("Only for this client.")] Guid? clientId = null,
        [Description("From 1.")] int page = 1,
        [Description("Rows per page, up to 200.")] int size = PageRequest.DefaultSize
    ) =>
        TypedResults.Ok(
            await opportunities.ListAsync(
                caller.OrganizationId,
                new OpportunityFilter(search, stage, salespersonId, clientId),
                new PageRequest(page, size),
                ct
            )
        );
}
