using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Timesheets.Application.SubmitTimesheet;
using SoftHouse.Timesheets.Events;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.Timesheets.Maps;

internal static class MapSubmit
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost($"{Endpoint.Month}/submit", Handler)
            .WithName("SubmitTimesheet")
            .WithSummary("Send your month for approval")
            .WithDescription(
                "The manager of each project approves its part. You can change the hours again after a rejection, or after you start a correction of an approved month."
            )
            .ProducesStandardErrors()
            .Produces<TimesheetSubmitted>();

    private static async Task<IResult> Handler(
        int year,
        int month,
        AppUserAuthenticated caller,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<TimesheetSubmitted>(
                new SubmitTimesheet(
                    caller.OrganizationId.Value,
                    caller.User,
                    new DateOnly(year, month, 1)
                ),
                ct
            )
        );
}
