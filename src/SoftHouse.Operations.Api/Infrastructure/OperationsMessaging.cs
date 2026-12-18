using SoftHouse.Delivery;
using SoftHouse.Sales.Contracts;
using SoftHouse.Timesheets;
using Wolverine;
using Wolverine.RabbitMQ;

namespace SoftHouse.Operations.Api.Infrastructure;

/// <summary>This host on the shared broker: its name and the messaging of its modules.</summary>
public static class OperationsMessaging
{
    /// <summary>Names the host's queues and nodes on the broker; Sales.Api has its own.</summary>
    public const string ServiceName = "operations-api";

    public static void Configure(WolverineOptions options)
    {
        DeliveryModule.ConfigureWolverine(options);
        TimesheetsModule.ConfigureWolverine(options);

        // Bound to its exchange by Sales, before Sales sends the first message.
        options.ListenToRabbitQueue(OpportunityWon.OperationsQueue);
    }
}
