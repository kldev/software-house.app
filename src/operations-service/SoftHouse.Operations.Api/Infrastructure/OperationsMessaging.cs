using SoftHouse.Delivery;
using SoftHouse.Delivery.Contracts;
using SoftHouse.Operations.Seed;
using SoftHouse.People;
using SoftHouse.Sales.Contracts;
using SoftHouse.Seed;
using SoftHouse.Timesheets;
using Wolverine;
using Wolverine.RabbitMQ;

namespace SoftHouse.Operations.Api.Infrastructure;

/// <summary>This host on the shared broker: its name and the messaging of its modules.</summary>
public static class OperationsMessaging
{
    /// <summary>Names the host's queues and nodes on the broker; Sales.Api has its own.</summary>
    public const string ServiceName = "operations-api";

    public static void Configure(WolverineOptions options, bool seedEnabled)
    {
        PeopleModule.ConfigureWolverine(options);
        DeliveryModule.ConfigureWolverine(options);
        TimesheetsModule.ConfigureWolverine(options);

        // Bound to its exchange by Sales, before Sales sends the first message.
        options.ListenToRabbitQueue(OpportunityWon.OperationsQueue);

        options
            .PublishMessage<ProjectBudgetThresholdReached>()
            .ToRabbitExchange(ProjectBudgetThresholdReached.Exchange, exchange =>
                exchange.BindQueue(ProjectBudgetThresholdReached.SalesQueue)
            );

        // The handler is always known, because an image has its code generated before any setting is; without the
        // queue nothing ever reaches it.
        options.Discovery.IncludeAssembly(typeof(DemoSalesWonHandler).Assembly);
        if (seedEnabled)
            options.ListenToRabbitQueue(DemoSalesWon.OperationsQueue);
    }
}
