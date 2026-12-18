using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Timesheets.Application.Port;

namespace SoftHouse.Operations.Api.Endpoints.Timesheets.Maps;

internal static class MapListBookable
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapGet($"{Endpoint.Month}/projects", Handler)
            .WithName("ListBookableProjects")
            .WithSummary("Projects you may book hours on in this month")
            .WithDescription(
                "In progress, with you on the team. A team joined a moment ago may appear with a short delay."
            )
            .ProducesStandardErrors()
            .Produces<IReadOnlyList<BookableProject>>();

    private static async Task<IResult> Handler(
        int year,
        int month,
        AppUserAuthenticated caller,
        ITimesheetQueries timesheets,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await timesheets.ListBookableAsync(
                caller.OrganizationId,
                caller.User.Id,
                new DateOnly(year, month, 1),
                ct
            )
        );
}
