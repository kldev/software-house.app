using System.ComponentModel;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Timesheets.Application;
using SoftHouse.Timesheets.Application.ApproveProjectHours;
using SoftHouse.Timesheets.Events;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.Timesheets.Maps;

internal static class MapApprove
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost($"{Endpoint.ProjectPart}/approve", Handler)
            .WithName("ApproveProjectHours")
            .WithSummary("Approve the hours on your project")
            .WithDescription("The month is approved once every project in it is.")
            .ProducesStandardErrors()
            .Produces<ProjectHoursApproved>();

    private static async Task<IResult> Handler(
        Guid timesheetId,
        Guid projectId,
        AppUserAuthenticated caller,
        ApproveProjectHoursRequest request,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<ProjectHoursApproved>(
                new ApproveProjectHours(
                    new Decision(
                        timesheetId,
                        projectId,
                        caller.OrganizationId.Value,
                        request.Submission,
                        caller.User
                    )
                ),
                ct
            )
        );

    private sealed record ApproveProjectHoursRequest(
        [property: Description(
            "The submission you read, so that you do not decide about other hours."
        )]
            int? Submission
    );
}
