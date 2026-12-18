using JasperFx.Events;
using Marten;
using SoftHouse.Delivery.Domain;
using SoftHouse.Delivery.Events;
using SoftHouse.Sales.Contracts;
using SoftHouse.SharedKernel.Time;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace SoftHouse.Delivery.Integration;

/// <summary>Sales won an opportunity: there is a project to deliver.</summary>
public static class OpportunityWonHandler
{
    /// <summary>
    /// Two deliveries of one message at the same moment can both find no project; the stream's id then stops the second
    /// one. Run once more, it finds the project and does nothing.
    /// </summary>
    public static void Configure(HandlerChain chain) =>
        chain.OnException<ExistingStreamIdCollisionException>().RetryOnce();

    /// <summary>The broker may deliver a message more than once; only the first one plans the project.</summary>
    public static async Task HandleAsync(
        OpportunityWon message,
        IDocumentSession session,
        IClock clock,
        CancellationToken ct
    )
    {
        var projectId = message.OpportunityId;
        if (await session.Events.FetchStreamStateAsync(projectId, ct) is not null)
            return;

        session.Events.StartStream<Project>(
            projectId,
            new ProjectPlanned(
                projectId,
                message.OrganizationId,
                message.OpportunityId,
                message.Title,
                message.Client.ToRef(),
                message.Salesperson,
                message.PricingModel,
                [.. message.Lines.Select(l => new BudgetLine(l.WorkType, l.Hours, l.HourlyRate))],
                message.FixedAmount,
                message.Currency,
                message.Total,
                message.PlannedStart,
                clock.UtcNow
            )
        );
    }
}
