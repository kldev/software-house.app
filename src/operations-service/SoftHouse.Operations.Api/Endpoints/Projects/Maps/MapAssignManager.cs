using System.ComponentModel;
using SoftHouse.Delivery.Application.AssignProjectManager;
using SoftHouse.Delivery.Events;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.Projects.Maps;

internal static class MapAssignManager
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{projectId:guid}/manager", Handler)
            .WithName("AssignProjectManager")
            .WithSummary("Assign the project manager")
            .WithDescription(
                "By any project manager, also to take a project over. The manager alone changes its status."
            )
            .RequireAuthorization(policy => policy.RequireRole(Roles.ProjectManager))
            .ProducesStandardErrors()
            .Produces<ProjectManagerAssigned>();

    private static async Task<IResult> Handler(
        Guid projectId,
        AppUserAuthenticated caller,
        AssignProjectManagerRequest request,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<ProjectManagerAssigned>(
                new AssignProjectManager(
                    projectId,
                    caller.OrganizationId.Value,
                    request.ManagerId,
                    caller.User
                ),
                ct
            )
        );

    private sealed record AssignProjectManagerRequest(
        [property: Description("Who will run the project; a project manager of this organization.")]
            Guid? ManagerId
    );
}
