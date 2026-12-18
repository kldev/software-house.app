using SoftHouse.Delivery.Application.RemoveMilestone;
using SoftHouse.Delivery.Events;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.Projects.Maps;

internal static class MapRemoveMilestone
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapDelete("/{projectId:guid}/milestones/{milestoneId:guid}", Handler)
            .WithName("RemoveMilestone")
            .WithSummary("Remove a milestone that is not reached")
            .WithDescription(
                "Only by the project's manager. A changed plan is a removed milestone and a new one."
            )
            .RequireAuthorization(policy => policy.RequireRole(Roles.ProjectManager))
            .ProducesStandardErrors()
            .Produces<MilestoneRemoved>();

    private static async Task<IResult> Handler(
        Guid projectId,
        Guid milestoneId,
        AppUserAuthenticated caller,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<MilestoneRemoved>(
                new RemoveMilestone(
                    projectId,
                    caller.OrganizationId.Value,
                    milestoneId,
                    caller.User
                ),
                ct
            )
        );
}
