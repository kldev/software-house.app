using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Timesheets.Application.ChangeTimeEntry;
using SoftHouse.Timesheets.Events;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.Timesheets.Maps;

internal static class MapChangeEntry
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost($"{Endpoint.Month}/entries/{{entryId:guid}}/change", Handler)
            .WithName("ChangeTimeEntry")
            .WithSummary("Correct an entry")
            .WithDescription("Send the whole entry as it should be, on a day of the same month.")
            .ProducesStandardErrors()
            .Produces<TimeEntryChanged>();

    private static async Task<IResult> Handler(
        int year,
        int month,
        Guid entryId,
        AppUserAuthenticated caller,
        TimeEntryRequest request,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<TimeEntryChanged>(
                new ChangeTimeEntry(
                    caller.OrganizationId.Value,
                    caller.User,
                    new DateOnly(year, month, 1),
                    entryId,
                    request.ToInput()
                ),
                ct
            )
        );
}
