using SoftHouse.Delivery.Application.Port;
using SoftHouse.Delivery.Projections;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.SharedKernel.Exceptions;

namespace SoftHouse.Operations.Api.Endpoints.Projects.Maps;

internal static class MapGet
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapGet("/{projectId:guid}", Handler)
            .WithName("GetProject")
            .WithSummary("One project with its budget and team")
            .WithDescription(
                "It has the id of the won opportunity it comes from, and appears a moment after the winning."
            )
            .ProducesStandardErrors()
            .Produces<ProjectDetails>();

    private static async Task<IResult> Handler(
        Guid projectId,
        AppUserAuthenticated caller,
        IProjectQueries projects,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await projects.GetAsync(projectId, caller.OrganizationId, ct)
                ?? throw new NotFoundException("Project", projectId)
        );
}
