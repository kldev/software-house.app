using System.ComponentModel;
using SoftHouse.Delivery.Application.CancelProject;
using SoftHouse.Delivery.Events;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.Projects.Maps;

internal static class MapCancel
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{projectId:guid}/cancel", Handler)
            .WithName("CancelProject")
            .WithSummary("Give up a planned project before it starts")
            .WithDescription(
                "Only by its manager. It is final; a project that has started is closed instead."
            )
            .RequireAuthorization(policy => policy.RequireRole(Roles.ProjectManager))
            .ProducesStandardErrors()
            .Produces<ProjectCancelled>();

    private static async Task<IResult> Handler(
        Guid projectId,
        AppUserAuthenticated caller,
        CancelProjectRequest request,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<ProjectCancelled>(
                new CancelProject(
                    projectId,
                    caller.OrganizationId.Value,
                    request.Reason,
                    caller.User
                ),
                ct
            )
        );

    private sealed record CancelProjectRequest(
        [property: Description("Why the project will not start, up to 500 characters.")]
            string? Reason
    );
}
