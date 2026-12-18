using Marten;
using Microsoft.Extensions.DependencyInjection;
using SoftHouse.Delivery.Application.Port;
using SoftHouse.Delivery.Infrastructure.Configuration;
using SoftHouse.Delivery.Infrastructure.Query;
using SoftHouse.SharedKernel.Snapshots;
using Wolverine;

namespace SoftHouse.Delivery;

/// <summary>
/// The Delivery module as its host sees it: what it puts in the host's store and what it adds to the host's messaging.
/// The module does not know which host runs it.
/// </summary>
public static class DeliveryModule
{
    /// <summary>The module's documents live in this schema of the host's database.</summary>
    public const string Schema = "delivery";

    public static void AddDeliveryModule(this IServiceCollection services)
    {
        services.AddScoped<IProjectQueries, ProjectQueries>();
        services.AddScoped<IProjectSnapshotRepository, ProjectSnapshots>();
    }

    public static void ConfigureMarten(StoreOptions options) =>
        ProjectsConfiguration.Configure(options);

    public static void ConfigureWolverine(WolverineOptions options) =>
        options.Discovery.IncludeAssembly(typeof(DeliveryModule).Assembly);
}
