using System.ComponentModel;
using SoftHouse.Delivery.Application.AddTeamMember;
using SoftHouse.Delivery.Events;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.Projects.Maps;

internal static class MapAddTeamMember
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{projectId:guid}/team", Handler)
            .WithName("AddTeamMember")
            .WithSummary("Put a person on the team for a time")
            .WithDescription(
                "Only by the project's manager. Somebody who comes back is added again."
            )
            .RequireAuthorization(policy => policy.RequireRole(Roles.ProjectManager))
            .ProducesStandardErrors()
            .Produces<TeamMemberAdded>(StatusCodes.Status201Created);

    private static async Task<IResult> Handler(
        Guid projectId,
        AppUserAuthenticated caller,
        AddTeamMemberRequest request,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Created(
            $"{ApiEndpoints.Projects}/{projectId}",
            await bus.InvokeAsync<TeamMemberAdded>(request.ToCommand(projectId, caller), ct)
        );

    private sealed record AddTeamMemberRequest(
        [property: Description("A person of this organization.")] Guid? UserId,
        [property: Description(
            "What they may book hours on; only work the project has a budget for."
        )]
            IReadOnlyList<WorkType>? WorkTypes,
        [property: Description("The first day.")] DateOnly? From,
        [property: Description("The last day, included; empty while it is open.")] DateOnly? To
    )
    {
        public AddTeamMember ToCommand(Guid projectId, AppUserAuthenticated caller) =>
            new(projectId, caller.OrganizationId.Value, UserId, WorkTypes, From, To, caller.User);
    }
}
