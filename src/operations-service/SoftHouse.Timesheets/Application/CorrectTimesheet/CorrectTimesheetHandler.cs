using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Time;
using SoftHouse.SharedKernel.Validation;
using SoftHouse.Timesheets.Domain;
using SoftHouse.Timesheets.Domain.ValueObjects;
using SoftHouse.Timesheets.Events;
using Wolverine.Marten;

namespace SoftHouse.Timesheets.Application.CorrectTimesheet;

public static class CorrectTimesheetHandler
{
    public const string NotApprovedMessage = "Only an approved month can be corrected.";

    [AggregateHandler]
    public static (TimesheetCorrectionStarted, Wolverine.Marten.Events) Handle(
        CorrectTimesheet command,
        Timesheet? timesheet,
        IClock clock
    )
    {
        if (timesheet is not { Status: TimesheetStatus.Approved })
            throw new BusinessRuleException(NotApprovedMessage);
        var errors = new Errors();
        var reason = errors.Take(
            CorrectionReason.TryCreate(command.Reason),
            nameof(command.Reason)
        );
        errors.ThrowIfAny();

        var @event = new TimesheetCorrectionStarted(
            timesheet.Id,
            command.OrganizationId,
            command.Person,
            reason.Value,
            clock.UtcNow
        );
        return (@event, [@event]);
    }
}
