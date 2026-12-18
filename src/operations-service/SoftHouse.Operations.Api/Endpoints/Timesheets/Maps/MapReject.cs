using System.ComponentModel;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Timesheets.Application;
using SoftHouse.Timesheets.Application.RejectTimesheet;
using SoftHouse.Timesheets.Events;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.Timesheets.Maps;

internal static class MapReject
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost($"{Endpoint.ProjectPart}/reject", Handler)
            .WithName("RejectTimesheet")
            .WithSummary("Send the whole month back to be corrected")
            .WithDescription("Approvals other managers gave no longer count: the hours may change.")
            .ProducesStandardErrors()
            .Produces<TimesheetRejected>();

    private static async Task<IResult> Handler(
        Guid timesheetId,
        Guid projectId,
        AppUserAuthenticated caller,
        RejectTimesheetRequest request,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<TimesheetRejected>(
                new RejectTimesheet(
                    new Decision(
                        timesheetId,
                        projectId,
                        caller.OrganizationId.Value,
                        request.Submission,
                        caller.User
                    ),
                    request.Reason
                ),
                ct
            )
        );

    private sealed record RejectTimesheetRequest(
        [property: Description(
            "The submission you read, so that you do not decide about other hours."
        )]
            int? Submission,
        [property: Description("What to correct, up to 500 characters.")] string? Reason
    );
}
