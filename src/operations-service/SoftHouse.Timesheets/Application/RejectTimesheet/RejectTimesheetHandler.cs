using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Time;
using SoftHouse.SharedKernel.Validation;
using SoftHouse.Timesheets.Domain;
using SoftHouse.Timesheets.Domain.ValueObjects;
using SoftHouse.Timesheets.Events;
using Wolverine.Marten;

namespace SoftHouse.Timesheets.Application.RejectTimesheet;

public static class RejectTimesheetHandler
{
    [AggregateHandler]
    public static async Task<(TimesheetRejected, Wolverine.Marten.Events)> HandleAsync(
        RejectTimesheet command,
        Timesheet? timesheet,
        IProjectSnapshotRepository projects,
        IClock clock,
        CancellationToken ct
    )
    {
        var (found, project) = await ApprovalRules.WaitingAsync(
            timesheet,
            command.Decision,
            projects,
            ct
        );
        var errors = new Errors();
        var reason = errors.Take(RejectionReason.TryCreate(command.Reason), nameof(command.Reason));
        errors.ThrowIfAny();

        var @event = new TimesheetRejected(
            found.Id,
            found.OrganizationId.Value,
            found.Person,
            found.Submission,
            project,
            reason.Value,
            command.Decision.Manager,
            clock.UtcNow
        );
        return (@event, [@event]);
    }
}
