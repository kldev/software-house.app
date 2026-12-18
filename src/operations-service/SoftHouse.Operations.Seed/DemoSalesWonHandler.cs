using Marten;
using SoftHouse.Seed;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace SoftHouse.Operations.Seed;

/// <summary>
/// Plays the project manager and the team after the demo sales, with the modules' own commands. Each command is a
/// transaction of its own, so every step looks at how far things are and does only what is missing: a repeated message
/// continues.
/// </summary>
public static class DemoSalesWonHandler
{
    /// <summary>
    /// The projects come with other messages, from another queue, and the people are added while the host starts: wait for
    /// them a little.
    /// </summary>
    public static void Configure(HandlerChain chain) =>
        chain
            .OnException<ProjectNotPlannedYetException>()
            .Or<NotFoundException>()
            .RetryWithCooldown(
                TimeSpan.FromMilliseconds(100),
                TimeSpan.FromMilliseconds(500),
                TimeSpan.FromSeconds(2),
                TimeSpan.FromSeconds(5),
                TimeSpan.FromSeconds(10)
            );

    public static async Task HandleAsync(
        DemoSalesWon message,
        IMessageBus bus,
        IQuerySession session,
        IUserSnapshotRepository users,
        CancellationToken ct
    )
    {
        foreach (var sale in message.Sales)
            if (await session.Events.FetchStreamStateAsync(sale.OpportunityId, ct) is null)
                throw new ProjectNotPlannedYetException(sale.OpportunityId);

        var people = new Dictionary<Guid, UserRef>();
        foreach (var id in new[] { DemoPeople.Pat, DemoPeople.Dev, DemoPeople.Tess })
            people[id] = (
                await OrganizationAccess.UserAsync(
                    users,
                    id,
                    OrganizationId.From(message.OrganizationId),
                    ct
                )
            ).ToRef();

        var delivery = new DemoDelivery(bus, session, message, people[DemoPeople.Pat], ct);
        var hours = new DemoHours(bus, session, message, people, ct);

        // Hours in between: a closed project takes no more of them.
        await delivery.StartAsync();
        await hours.BookAsync();
        await delivery.FinishAsync();
    }
}

/// <summary>The real message about this sale has not been handled yet.</summary>
public sealed class ProjectNotPlannedYetException(Guid projectId)
    : Exception($"Project {projectId} is not planned yet.");
