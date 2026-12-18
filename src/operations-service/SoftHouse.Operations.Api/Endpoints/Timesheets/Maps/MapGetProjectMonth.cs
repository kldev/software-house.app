using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.Timesheets.Application.Port;

namespace SoftHouse.Operations.Api.Endpoints.Timesheets.Maps;

internal static class MapGetProjectMonth
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(Endpoint.ProjectPart, Handler)
            .WithName("GetProjectMonth")
            .WithSummary("The entries of somebody's month on a project you manage")
            .WithDescription("Only once the month was sent for approval.")
            .ProducesStandardErrors()
            .Produces<ProjectMonth>();

    private static async Task<IResult> Handler(
        Guid timesheetId,
        Guid projectId,
        AppUserAuthenticated caller,
        ITimesheetQueries timesheets,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await timesheets.GetProjectMonthAsync(
                timesheetId,
                projectId,
                caller.OrganizationId,
                caller.User.Id,
                ct
            ) ?? throw new NotFoundException("Timesheet", timesheetId)
        );
}
