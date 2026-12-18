using System.ComponentModel;
using SoftHouse.Delivery.Application.HoldProject;
using SoftHouse.Delivery.Events;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.Projects.Maps;

internal static class MapHold
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{projectId:guid}/hold", Handler)
            .WithName("HoldProject")
            .WithSummary("Stop the work on an active project for a while")
            .WithDescription("Only by its manager.")
            .RequireAuthorization(policy => policy.RequireRole(Roles.ProjectManager))
            .ProducesStandardErrors()
            .Produces<ProjectPutOnHold>();

    private static async Task<IResult> Handler(
        Guid projectId,
        AppUserAuthenticated caller,
        HoldProjectRequest request,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<ProjectPutOnHold>(
                new HoldProject(
                    projectId,
                    caller.OrganizationId.Value,
                    request.Reason,
                    caller.User
                ),
                ct
            )
        );

    private sealed record HoldProjectRequest(
        [property: Description("Why the work stops, up to 500 characters.")] string? Reason
    );
}
