using System.ComponentModel;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.SharedKernel.Paging;
using SoftHouse.Timesheets.Application.Port;

namespace SoftHouse.Operations.Api.Endpoints.Timesheets.Maps;

internal static class MapListToApprove
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapGet("/to-approve", Handler)
            .WithName("ListTimesheetsToApprove")
            .WithSummary("Months waiting for you, the longest waiting first")
            .WithDescription(
                "Only hours on projects you manage. A change made a moment ago may appear with a short delay."
            )
            .ProducesStandardErrors()
            .Produces<Slice<TimesheetToApprove>>();

    private static async Task<IResult> Handler(
        AppUserAuthenticated caller,
        ITimesheetQueries timesheets,
        CancellationToken ct,
        [Description("From 1.")] int page = 1,
        [Description("Rows per page, up to 200.")] int size = PageRequest.DefaultSize
    ) =>
        TypedResults.Ok(
            await timesheets.ListToApproveAsync(
                caller.OrganizationId,
                caller.User.Id,
                new PageRequest(page, size),
                ct
            )
        );
}
