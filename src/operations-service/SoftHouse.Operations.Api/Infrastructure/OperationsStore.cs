using Marten;
using SoftHouse.Delivery;
using SoftHouse.Timesheets;

namespace SoftHouse.Operations.Api.Infrastructure;

/// <summary>
/// What this host puts in its Marten store (database softhouse_operations): Delivery and Timesheets share it, each in
/// its own schema. The DbMigrator applies the same configuration, so a module added here is migrated too.
/// </summary>
public static class OperationsStore
{
    public static void Configure(StoreOptions options)
    {
        DeliveryModule.ConfigureMarten(options);
        TimesheetsModule.ConfigureMarten(options);
    }
}
