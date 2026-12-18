using JasperFx;
using Marten;
using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Events;
using SoftHouse.SharedKernel.Tenant;
using SoftHouse.Timesheets.Contracts;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace SoftHouse.Delivery.Integration;

/// <summary>
/// A month of somebody's work is final: its hours use up the budgets of the projects in it, all in one transaction. Also
/// of a closed project, because the work was done before and is often approved after.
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

    public static async Task HandleAsync(
        TimesheetApproved message,
        IDocumentSession session,
        CancellationToken ct
    )
    {
        foreach (var lines in message.Lines.GroupBy(line => line.ProjectId))
        {
            var stream = await session.Events.FetchForWriting<Project>(lines.Key, ct);
            var project = OrganizationAccess.Found(
                stream.Aggregate,
                OrganizationId.From(message.OrganizationId),
                "Project",
                lines.Key
            );
            if (project.HasBooked(message.TimesheetId))
                continue;

            stream.AppendOne(
                new HoursBooked(
                    project.Id,
                    message.OrganizationId,
                    message.TimesheetId,
                    message.Person,
                    message.Month,
                    [.. lines.Select(line => new BookedHours(line.WorkType, line.Hours))],
                    message.OccurredAt
                )
            );
        }
    }
}
