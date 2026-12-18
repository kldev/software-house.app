using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Time;
using SoftHouse.Timesheets.Domain;
using SoftHouse.Timesheets.Events;
using Wolverine.Marten;

namespace SoftHouse.Timesheets.Application.SubmitTimesheet;

public static class SubmitTimesheetHandler
{
    public const string EmptyMessage = "There are no hours in this month to approve.";
    public const string AlreadySentMessage = "This month was already sent for approval.";

    [AggregateHandler]
    public static (TimesheetSubmitted, Wolverine.Marten.Events) Handle(
        SubmitTimesheet command,
        Timesheet? timesheet,
        IClock clock
    )
    {
        // Nobody has to open a month, so one without a stream is empty, not missing.
        if (timesheet is null)
            throw new BusinessRuleException(EmptyMessage);
        if (!timesheet.CanBeChanged)
            throw new BusinessRuleException(AlreadySentMessage);
        var projects = timesheet.HoursPerProject();
        if (projects.Count == 0)
            throw new BusinessRuleException(EmptyMessage);

        var @event = new TimesheetSubmitted(
            timesheet.Id,
            command.OrganizationId,
            command.Person,
            timesheet.Submission + 1,
            projects,
            clock.UtcNow
        );
        return (@event, [@event]);
    }
}
