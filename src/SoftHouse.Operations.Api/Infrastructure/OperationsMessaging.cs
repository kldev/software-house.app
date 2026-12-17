using SoftHouse.Delivery;
using SoftHouse.Timesheets;
using Wolverine;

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
    }
}
