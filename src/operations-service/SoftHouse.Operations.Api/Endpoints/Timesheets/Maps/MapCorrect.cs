using System.ComponentModel;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Timesheets.Application.CorrectTimesheet;
using SoftHouse.Timesheets.Events;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.Timesheets.Maps;

internal static class MapCorrect
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost($"{Endpoint.Month}/correct", Handler)
            .WithName("CorrectTimesheet")
            .WithSummary("Open your approved month again")
            .WithDescription(
                "Change the hours and send the month again. Until it is approved again, the budgets keep the hours approved before; then only the difference is booked."
            )
            .ProducesStandardErrors()
            .Produces<TimesheetCorrectionStarted>();

    private static async Task<IResult> Handler(
        int year,
        int month,
        AppUserAuthenticated caller,
        CorrectTimesheetRequest request,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<TimesheetCorrectionStarted>(
                new CorrectTimesheet(
                    caller.OrganizationId.Value,
                    caller.User,
                    new DateOnly(year, month, 1),
                    request.Reason
                ),
                ct
            )
        );

    private sealed record CorrectTimesheetRequest(
        [property: Description("What was wrong, for the managers; up to 500 characters.")]
            string? Reason
    );
}
