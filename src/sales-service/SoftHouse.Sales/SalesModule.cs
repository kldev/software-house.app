using Marten;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SoftHouse.Sales.Application.Port;
using SoftHouse.Sales.Infrastructure.Configuration;
using SoftHouse.Sales.Infrastructure.Persistence;
using SoftHouse.Sales.Infrastructure.Query;
using SoftHouse.Sales.Reports.ReadModel;
using Wolverine;

namespace SoftHouse.Sales;

/// <summary>
/// The Sales module as its host sees it: what it puts in the host's store and what it adds to the host's messaging.
/// The module does not know which host runs it.
/// </summary>
public static class SalesModule
{
    /// <summary>The module's documents live in this schema of the host's database.</summary>
    public const string Schema = "sales";

    public static void AddSalesModule(this IServiceCollection services)
    {
        services.AddScoped<IClientReservations, ClientReservations>();
        services.AddScoped<IClientQueries, ClientQueries>();
        services.AddScoped<IClientSnapshots, ClientSnapshots>();
        services.AddScoped<IOpportunityQueries, OpportunityQueries>();
        services.AddScoped<ISalesFunnelReport, SalesFunnelReport>();
        // On the host's pool, not on one of its own.
        services.AddDbContext<SalesFunnelDbContext>(
            (provider, options) =>
                options.UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>())
        );
    }

    public static void ConfigureMarten(StoreOptions options)
    {
        TrigramIndex.AddExtension(options);
        ClientsConfiguration.Configure(options);
        OpportunitiesConfiguration.Configure(options);
    }

    public static void ConfigureWolverine(WolverineOptions options) =>
        options.Discovery.IncludeAssembly(typeof(SalesModule).Assembly);
}
