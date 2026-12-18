using SoftHouse.Sales.Contracts;
using Wolverine;
using Wolverine.RabbitMQ;

namespace SoftHouse.Sales.Api.Infrastructure;

/// <summary>This host on the shared broker: its name and the messaging of its modules.</summary>
public static class SalesMessaging
{
    /// <summary>Names the host's queues and nodes on the broker; Operations.Api has its own.</summary>
    public const string ServiceName = "sales-api";

    public static void Configure(WolverineOptions options)
    {
        SalesModule.ConfigureWolverine(options);

        options
            .PublishMessage<OpportunityWon>()
            .ToRabbitExchange(OpportunityWon.Exchange, exchange =>
                exchange.BindQueue(OpportunityWon.OperationsQueue)
            );
    }
}
