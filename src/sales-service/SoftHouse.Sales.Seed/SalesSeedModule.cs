using Microsoft.Extensions.DependencyInjection;
using SoftHouse.Seed;

namespace SoftHouse.Sales.Seed;

public static class SalesSeedModule
{
    public static void AddSalesSeed(this IServiceCollection services)
    {
        services.AddSeedClock();
        services.AddScoped<SalesSeeder>();
    }
}
