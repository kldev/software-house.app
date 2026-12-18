using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Timesheets.Application.RemoveTimeEntry;
using SoftHouse.Timesheets.Events;
using Wolverine;

namespace SoftHouse.Operations.Api.Endpoints.Timesheets.Maps;

internal static class MapRemoveEntry
{
    public static void Map(RouteGroupBuilder group) =>
        group
            .MapPost($"{Endpoint.Month}/entries/{{entryId:guid}}/remove", Handler)
            .WithName("RemoveTimeEntry")
            .WithSummary("Take back an entry booked by mistake")
            .ProducesStandardErrors()
            .Produces<TimeEntryRemoved>();

    private static async Task<IResult> Handler(
        int year,
        int month,
        Guid entryId,
        AppUserAuthenticated caller,
        IMessageBus bus,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await bus.InvokeAsync<TimeEntryRemoved>(
                new RemoveTimeEntry(
                    caller.OrganizationId.Value,
                    caller.User,
                    new DateOnly(year, month, 1),
                    entryId
                ),
                ct
            )
        );
}
