using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Timesheets.Application.Port;
using SoftHouse.Timesheets.Projections;

namespace SoftHouse.Operations.Api.Endpoints.Timesheets.Maps;

internal static class MapGetMonth
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(Endpoint.Month, Handler)
            .WithName("GetMyTimesheet")
            .WithSummary("Your month with every entry")
            .WithDescription("Empty when you have not booked anything in it.")
            .ProducesStandardErrors()
            .Produces<TimesheetDetails>();

    private static async Task<IResult> Handler(
        int year,
        int month,
        AppUserAuthenticated caller,
        ITimesheetQueries timesheets,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await timesheets.GetAsync(
                caller.OrganizationId,
                caller.User,
                new DateOnly(year, month, 1),
                ct
            )
        );
}
