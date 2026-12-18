using System.ComponentModel;
using SoftHouse.Delivery.Application.Port;
using SoftHouse.Delivery.Domain;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.SharedKernel.Paging;

namespace SoftHouse.Operations.Api.Endpoints.Projects.Maps;

internal static class MapList
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapGet("", Handler)
            .WithName("ListProjects")
            .WithSummary("List the organization's projects, the last sold first")
            .WithDescription("A change made a moment ago may appear with a short delay.")
            .ProducesStandardErrors()
            .Produces<Slice<ProjectListItem>>();

    private static async Task<IResult> Handler(
        AppUserAuthenticated caller,
        IProjectQueries projects,
        CancellationToken ct,
        [Description("Only with this status.")] ProjectStatus? status = null,
        [Description("Only run by this person.")] Guid? managerId = null,
        [Description("From 1.")] int page = 1,
        [Description("Rows per page, up to 200.")] int size = PageRequest.DefaultSize
    ) =>
        TypedResults.Ok(
            await projects.ListAsync(
                caller.OrganizationId,
                new ProjectFilter(status, managerId),
                new PageRequest(page, size),
                ct
            )
        );
}
