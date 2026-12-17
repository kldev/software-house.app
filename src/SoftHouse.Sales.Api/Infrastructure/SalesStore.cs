using Marten;
using SoftHouse.Sales;

namespace SoftHouse.Sales.Api.Infrastructure;

/// <summary>
/// What this host puts in its Marten store (database softhouse_sales). The DbMigrator applies the same
/// configuration, so a module added here is migrated too.
/// </summary>
public static class SalesStore
{
    public static void Configure(StoreOptions options) => SalesModule.ConfigureMarten(options);
}
