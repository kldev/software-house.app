using System.ComponentModel;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Sales.Application.Port;

namespace SoftHouse.Sales.Api.Endpoints.Reports.Maps;

internal static class MapSalesFunnel
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapGet("funnel", Handler)
            .WithName("GetSalesFunnelReport")
            .WithSummary("How far opportunities get, from a lead to a sale")
            .WithDescription("A change made a moment ago may appear with a short delay.")
            .ProducesStandardErrors()
            .Produces<SalesFunnel>();

    private static async Task<IResult> Handler(
        AppUserAuthenticated caller,
        ISalesFunnelReport report,
        CancellationToken ct,
        [Description("Only opportunities opened at that moment or later.")]
            DateTimeOffset? openedFrom = null
    ) => TypedResults.Ok(await report.ReadAsync(caller.OrganizationId, openedFrom, ct));
}
