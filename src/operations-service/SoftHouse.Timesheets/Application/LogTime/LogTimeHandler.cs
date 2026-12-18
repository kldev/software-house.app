using JasperFx.Events;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.SharedKernel.Time;
using SoftHouse.Timesheets.Domain;
using SoftHouse.Timesheets.Events;
using Wolverine.ErrorHandling;
using Wolverine.Marten;
using Wolverine.Runtime.Handlers;

namespace SoftHouse.Timesheets.Application.LogTime;

public static class LogTimeHandler
{
    /// <summary>
    /// Of two first entries of a month at the same moment one opens the timesheet; the other, run once more, finds it
    /// open and adds to it.
    /// </summary>
    public static void Configure(HandlerChain chain) =>
        chain.OnException<ExistingStreamIdCollisionException>().RetryOnce();

    /// <summary>The first entry of a month opens its timesheet: nobody has to do it before.</summary>
    [AggregateHandler]
    public static async Task<(TimeEntryLogged, Wolverine.Marten.Events)> HandleAsync(
        LogTime command,
        Timesheet? timesheet,
        IProjectSnapshotRepository projects,
        IClock clock,
        CancellationToken ct
    )
    {
        TimeEntryRules.CheckEditable(timesheet);
        var now = clock.UtcNow;
        var entry = await TimeEntryRules.CheckAsync(
            command.Entry,
            Guid.CreateVersion7(),
            command.Person.Id,
            OrganizationId.From(command.OrganizationId),
            timesheet,
            projects,
            now,
            ct
        );

        var logged = new TimeEntryLogged(
            command.TimesheetId,
            command.OrganizationId,
            command.Person,
            entry,
            now
        );
        if (timesheet is not null)
            return (logged, [logged]);

        var opened = new TimesheetOpened(
            command.TimesheetId,
            command.OrganizationId,
            command.Person,
            new DateOnly(entry.Day.Year, entry.Day.Month, 1),
            now
        );
        return (logged, [opened, logged]);
    }
}
