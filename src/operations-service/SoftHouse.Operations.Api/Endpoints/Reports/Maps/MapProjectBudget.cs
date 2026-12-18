using System.ComponentModel;
using SoftHouse.Delivery.Application.Port;
using SoftHouse.Delivery.Domain;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Paging;

namespace SoftHouse.Operations.Api.Endpoints.Reports.Maps;

internal static class MapProjectBudget
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapGet("project-budget", Handler)
            .WithName("GetProjectBudgetReport")
            .WithSummary("Sold and used hours of every project, the most used budget first")
            .WithDescription("A change made a moment ago may appear with a short delay.")
            .ProducesStandardErrors()
            .Produces<Slice<ProjectBudgetItem>>();

    private static async Task<IResult> Handler(
        AppUserAuthenticated caller,
        IProjectBudgetReport report,
        CancellationToken ct,
        [Description("Only with this status.")] ProjectStatus? status = null,
        [Description("Only paid this way.")] PricingModel? pricingModel = null,
        [Description("From 1.")] int page = 1,
        [Description("Rows per page, up to 200.")] int size = PageRequest.DefaultSize
    ) =>
        TypedResults.Ok(
            await report.ListAsync(
                caller.OrganizationId,
                new ProjectBudgetFilter(status, pricingModel),
                new PageRequest(page, size),
                ct
            )
        );
}
