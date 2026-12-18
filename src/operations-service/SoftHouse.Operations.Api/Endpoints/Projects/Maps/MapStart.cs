using SoftHouse.Delivery.Application.StartProject;
using SoftHouse.Delivery.Events;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.Projects.Maps;

internal static class MapStart
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{projectId:guid}/start", Handler)
            .WithName("StartProject")
            .WithSummary("Start the work on a planned project")
            .WithDescription("Only by its manager.")
            .RequireAuthorization(policy => policy.RequireRole(Roles.ProjectManager))
            .ProducesStandardErrors()
            .Produces<ProjectStarted>();

    private static async Task<IResult> Handler(
        Guid projectId,
        AppUserAuthenticated caller,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<ProjectStarted>(
                new StartProject(projectId, caller.OrganizationId.Value, caller.User),
                ct
            )
        );
}
