using SoftHouse.Delivery.Contracts;
using SoftHouse.Sales.Contracts;
using SoftHouse.Seed;
using Wolverine;
using Wolverine.RabbitMQ;

namespace SoftHouse.Sales.Api.Infrastructure;

/// <summary>This host on the shared broker: its name and the messaging of its modules.</summary>
public static class SalesMessaging
{
    /// <summary>Names the host's queues and nodes on the broker; Operations.Api has its own.</summary>
    public const string ServiceName = "sales-api";

    public static void Configure(WolverineOptions options, bool seedEnabled)
    {
        SalesModule.ConfigureWolverine(options);

        options
            .PublishMessage<OpportunityWon>()
            .ToRabbitExchange(OpportunityWon.Exchange, exchange =>
                exchange.BindQueue(OpportunityWon.OperationsQueue)
            );

        // Bound to its exchange by Operations, before Operations sends the first message.
        options.ListenToRabbitQueue(ProjectBudgetThresholdReached.SalesQueue);

        if (seedEnabled)
            options
                .PublishMessage<DemoSalesWon>()
                .ToRabbitExchange(DemoSalesWon.Exchange, exchange =>
                    exchange.BindQueue(DemoSalesWon.OperationsQueue)
                );
    }
}
