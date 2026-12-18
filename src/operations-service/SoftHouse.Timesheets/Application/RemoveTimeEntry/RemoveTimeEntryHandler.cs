using SoftHouse.SharedKernel.Time;
using SoftHouse.Timesheets.Domain;
using SoftHouse.Timesheets.Events;
using Wolverine.Marten;

namespace SoftHouse.Timesheets.Application.RemoveTimeEntry;

public static class RemoveTimeEntryHandler
{
    [AggregateHandler]
    public static (TimeEntryRemoved, Wolverine.Marten.Events) Handle(
        RemoveTimeEntry command,
        Timesheet? timesheet,
        IClock clock
    )
    {
        var found = TimeEntryRules.WithEntry(timesheet, command.OrganizationId, command.EntryId);

        var @event = new TimeEntryRemoved(
            found.Id,
            command.OrganizationId,
            command.Person,
            command.EntryId,
            clock.UtcNow
        );
        return (@event, [@event]);
    }
}
