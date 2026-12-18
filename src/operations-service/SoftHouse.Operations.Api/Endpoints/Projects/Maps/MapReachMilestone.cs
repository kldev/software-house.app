using SoftHouse.Delivery.Application.ReachMilestone;
using SoftHouse.Delivery.Events;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.Projects.Maps;

internal static class MapReachMilestone
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{projectId:guid}/milestones/{milestoneId:guid}/reach", Handler)
            .WithName("ReachMilestone")
            .WithSummary("Say that a milestone is reached")
            .WithDescription(
                "Only by the project's manager, after the project has started. It is final."
            )
            .RequireAuthorization(policy => policy.RequireRole(Roles.ProjectManager))
            .ProducesStandardErrors()
            .Produces<MilestoneReached>();

    private static async Task<IResult> Handler(
        Guid projectId,
        Guid milestoneId,
        AppUserAuthenticated caller,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<MilestoneReached>(
                new ReachMilestone(
                    projectId,
                    caller.OrganizationId.Value,
                    milestoneId,
                    caller.User
                ),
                ct
            )
        );
}
