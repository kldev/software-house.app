using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Time;
using SoftHouse.Timesheets.Domain;
using SoftHouse.Timesheets.Events;
using Wolverine.Marten;

namespace SoftHouse.Timesheets.Application.ChangeTimeEntry;

public static class ChangeTimeEntryHandler
{
    public const string OtherMonthMessage =
        "An entry stays in its month. Remove it and book the hours on the other day.";

    [AggregateHandler]
    public static async Task<(TimeEntryChanged, Wolverine.Marten.Events)> HandleAsync(
        ChangeTimeEntry command,
        Timesheet? timesheet,
        IProjectSnapshotRepository projects,
        IClock clock,
        CancellationToken ct
    )
    {
        var found = TimeEntryRules.WithEntry(timesheet, command.OrganizationId, command.EntryId);
        var entry = await TimeEntryRules.CheckAsync(
            command.Entry,
            command.EntryId,
            command.Person.Id,
            found.OrganizationId,
            found,
            projects,
            clock.UtcNow,
            ct
        );
        if ((entry.Day.Year, entry.Day.Month) != (command.Month.Year, command.Month.Month))
            throw new BusinessRuleException(OtherMonthMessage);

        var @event = new TimeEntryChanged(
            found.Id,
            command.OrganizationId,
            command.Person,
            entry,
            clock.UtcNow
        );
        return (@event, [@event]);
    }
}
