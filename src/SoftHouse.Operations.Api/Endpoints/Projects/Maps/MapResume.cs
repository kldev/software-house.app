using SoftHouse.Delivery.Application.ResumeProject;
using SoftHouse.Delivery.Events;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.Projects.Maps;

internal static class MapResume
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{projectId:guid}/resume", Handler)
            .WithName("ResumeProject")
            .WithSummary("Go on with a project that is on hold")
            .WithDescription("Only by its manager.")
            .RequireAuthorization(policy => policy.RequireRole(Roles.ProjectManager))
            .ProducesStandardErrors()
            .Produces<ProjectResumed>();

    private static async Task<IResult> Handler(
        Guid projectId,
        AppUserAuthenticated caller,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<ProjectResumed>(
                new ResumeProject(projectId, caller.OrganizationId.Value, caller.User),
                ct
            )
        );
}
