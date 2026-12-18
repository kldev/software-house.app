using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Timesheets.Application.LogTime;
using SoftHouse.Timesheets.Events;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.Timesheets.Maps;

internal static class MapLogTime
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost("/entries", Handler)
            .WithName("LogTime")
            .WithSummary("Book hours on a project")
            .WithDescription("The first entry of a month opens its timesheet.")
            .ProducesStandardErrors()
            .Produces<TimeEntryLogged>(StatusCodes.Status201Created);

    private static async Task<IResult> Handler(
        AppUserAuthenticated caller,
        TimeEntryRequest request,
        IMessageBus bus,
        CancellationToken ct
    )
    {
        var logged = await bus.InvokeAsync<TimeEntryLogged>(
            new LogTime(caller.OrganizationId.Value, caller.User, request.ToInput()),
            ct
        );
        var day = logged.Entry.Day;
        return TypedResults.Created($"{ApiEndpoints.Timesheets}/{day.Year}/{day.Month}", logged);
    }
}
