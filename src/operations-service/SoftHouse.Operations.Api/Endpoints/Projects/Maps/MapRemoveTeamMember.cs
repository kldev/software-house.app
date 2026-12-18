using System.ComponentModel;
using SoftHouse.Delivery.Application.RemoveTeamMember;
using SoftHouse.Delivery.Events;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.Projects.Maps;

internal static class MapRemoveTeamMember
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/{projectId:guid}/team/{userId:guid}/remove", Handler)
            .WithName("RemoveTeamMember")
            .WithSummary("Take a person off the team from a day on")
            .WithDescription("Only by the project's manager. The time before that day stays.")
            .RequireAuthorization(policy => policy.RequireRole(Roles.ProjectManager))
            .ProducesStandardErrors()
            .Produces<TeamMemberRemoved>();

    private static async Task<IResult> Handler(
        Guid projectId,
        Guid userId,
        AppUserAuthenticated caller,
        RemoveTeamMemberRequest request,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<TeamMemberRemoved>(
                new RemoveTeamMember(
                    projectId,
                    caller.OrganizationId.Value,
                    userId,
                    request.From,
                    caller.User
                ),
                ct
            )
        );

    private sealed record RemoveTeamMemberRequest(
        [property: Description("The first day they are no longer on the team.")] DateOnly? From
    );
}
