using System.ComponentModel;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.SharedKernel.Paging;
using SoftHouse.SharedKernel.Security;
using SoftHouse.Timesheets.Application.Port;

namespace SoftHouse.Operations.Api.Endpoints.Reports.Maps;

internal static class MapPersonHours
{
    /// <summary>No money in it, but who worked how much: only for those who run the projects.</summary>
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapGet($"person-hours{Timesheets.Endpoint.Month}", Handler)
            .RequireAuthorization(policy => policy.RequireRole(Roles.ProjectManager))
            .WithName("GetPersonHoursReport")
            .WithSummary("Booked and approved hours of every person in a month")
            .WithDescription(
                "Also people on the team of a project in progress who booked nothing: they have no status. A change made a moment ago may appear with a short delay."
            )
            .ProducesStandardErrors()
            .Produces<Slice<PersonHoursItem>>();

    private static async Task<IResult> Handler(
        int year,
        int month,
        AppUserAuthenticated caller,
        IPersonHoursReport report,
        CancellationToken ct,
        [Description("From 1.")] int page = 1,
        [Description("Rows per page, up to 200.")] int size = PageRequest.DefaultSize
    ) =>
        TypedResults.Ok(
            await report.ListAsync(
                caller.OrganizationId,
                new DateOnly(year, month, 1),
                new PageRequest(page, size),
                ct
            )
        );
}
