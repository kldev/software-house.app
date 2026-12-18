using JasperFx;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Time;
using SoftHouse.Timesheets.Contracts;
using SoftHouse.Timesheets.Domain;
using SoftHouse.Timesheets.Events;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Marten;
using Wolverine.Runtime.Handlers;

namespace SoftHouse.Timesheets.Application.ApproveProjectHours;

public static class ApproveProjectHoursHandler
{
    /// <summary>
    /// Managers of two projects may approve at the same moment. The later one runs once more, so that it sees whether
    /// it is the last, and neither has to repeat the request.
    /// </summary>
    public static void Configure(HandlerChain chain) =>
        chain.OnException<ConcurrencyException>().RetryOnce();

    /// <summary>With the last approval the hours leave the module, in the same transaction.</summary>
    [AggregateHandler]
    public static async Task<(
        ProjectHoursApproved,
        Wolverine.Marten.Events,
        OutgoingMessages
    )> HandleAsync(
        ApproveProjectHours command,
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

        var now = clock.UtcNow;
        var approved = new ProjectHoursApproved(
            found.Id,
            found.OrganizationId.Value,
            found.Person,
            found.Submission,
            project,
            command.Decision.Manager,
            now
        );
        if (found.WaitingCount > 1)
            return (approved, [approved], []);

        var completed = new TimesheetFullyApproved(
            found.Id,
            found.OrganizationId.Value,
            found.Person,
            found.Submission,
            now
        );
        var message = new TimesheetApproved(
            found.Id,
            found.OrganizationId.Value,
            found.Person,
            found.Month,
            found.HoursPerWorkType(),
            now
        );
        return (approved, [approved, completed], [message]);
    }
}
