using SoftHouse.Delivery.Application.CloseProject;
using SoftHouse.Delivery.Events;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.Projects.Maps;

internal static class MapClose
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{projectId:guid}/close", Handler)
            .WithName("CloseProject")
            .WithSummary("Close an active project or one on hold")
            .WithDescription(
                "Only by its manager. Final: nothing about the project can change afterwards."
            )
            .RequireAuthorization(policy => policy.RequireRole(Roles.ProjectManager))
            .ProducesStandardErrors()
            .Produces<ProjectClosed>();

    private static async Task<IResult> Handler(
        Guid projectId,
        AppUserAuthenticated caller,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<ProjectClosed>(
                new CloseProject(projectId, caller.OrganizationId.Value, caller.User),
                ct
            )
        );
}
