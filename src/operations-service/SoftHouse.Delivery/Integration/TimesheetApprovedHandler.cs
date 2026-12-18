using JasperFx;
using Marten;
using SoftHouse.Delivery.Contracts;
using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.Timesheets.Contracts;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace SoftHouse.Delivery.Integration;

/// <summary>
/// A month of somebody's work is approved: its hours use up the budgets of the projects in it, all in one transaction. A
/// corrected month brings only the difference. Also of a closed project, because the work was done before and is often
/// approved after.
/// </summary>
public static class TimesheetApprovedHandler
{
    /// <summary>At the end of a month a whole team is approved at once, and all of it lands on the same project.</summary>
    public static void Configure(HandlerChain chain) =>
        chain
            .OnException<ConcurrencyException>()
            .RetryWithCooldown(
                TimeSpan.FromMilliseconds(50),
                TimeSpan.FromMilliseconds(200),
                TimeSpan.FromMilliseconds(500),
                TimeSpan.FromSeconds(2),
                TimeSpan.FromSeconds(5)
            );

    /// <summary>The returned messages tell Sales about every budget threshold the hours have reached.</summary>
    public static async Task<OutgoingMessages> HandleAsync(
        TimesheetApproved message,
        IDocumentSession session,
        CancellationToken ct
    )
    {
        var messages = new OutgoingMessages();
        foreach (var lines in message.Lines.GroupBy(line => line.ProjectId))
        {
            var stream = await session.Events.FetchForWriting<Project>(lines.Key, ct);
            var project = OrganizationAccess.Found(
                stream.Aggregate,
                OrganizationId.From(message.OrganizationId),
                "Project",
                lines.Key
            );
            if (project.HasBooked(message.TimesheetId, message.Submission))
                continue;

            stream.AppendOne(
                new HoursBooked(
                    project.Id,
                    message.OrganizationId,
                    message.TimesheetId,
                    message.Submission,
                    message.Person,
                    message.Month,
                    [.. lines.Select(line => new BookedHours(line.WorkType, line.Hours))],
                    message.OccurredAt
                )
            );

            var hours = lines.Sum(line => line.Hours);
            if (project.ThresholdReachedWith(hours) is not { } threshold)
                continue;
            var reached = new BudgetThresholdReached(
                project.Id,
                message.OrganizationId,
                threshold,
                project.UsedHours + hours,
                project.BudgetHours,
                message.OccurredAt
            );
            stream.AppendOne(reached);
            messages.Add(
                new ProjectBudgetThresholdReached(
                    project.Id,
                    project.OpportunityId,
                    message.OrganizationId,
                    project.Name,
                    threshold,
                    reached.UsedHours,
                    reached.BudgetHours,
                    reached.OccurredAt
                )
            );
        }

        return messages;
    }
}
