using System.ComponentModel;
using SoftHouse.Delivery.Application.AddMilestone;
using SoftHouse.Delivery.Events;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.Projects.Maps;

internal static class MapAddMilestone
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{projectId:guid}/milestones", Handler)
            .WithName("AddMilestone")
            .WithSummary("Add a milestone to a project")
            .WithDescription("Only by the project's manager, also before the project starts.")
            .RequireAuthorization(policy => policy.RequireRole(Roles.ProjectManager))
            .ProducesStandardErrors()
            .Produces<MilestoneAdded>(StatusCodes.Status201Created);

    private static async Task<IResult> Handler(
        Guid projectId,
        AppUserAuthenticated caller,
        AddMilestoneRequest request,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Created(
            $"{ApiEndpoints.Projects}/{projectId}",
            await bus.InvokeAsync<MilestoneAdded>(request.ToCommand(projectId, caller), ct)
        );

    private sealed record AddMilestoneRequest(
        [property: Description("What will be ready, up to 200 characters.")] string? Name,
        [property: Description("The day it is due.")] DateOnly? DueOn
    )
    {
        public AddMilestone ToCommand(Guid projectId, AppUserAuthenticated caller) =>
            new(projectId, caller.OrganizationId.Value, Name, DueOn, caller.User);
    }
}
