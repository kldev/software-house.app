using JasperFx.Events.Daemon;
using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Wolverine.Marten;

namespace SoftHouse.Hosting.Database;

public static class SetupMarten
{
    /// <summary>
    /// The host's Marten store: the shared event store settings (<see cref="HostStore"/>) plus what the host's modules
    /// put in it (<paramref name="configureStore"/>, e.g. <c>SalesStore.Configure</c>).
    /// </summary>
    public static void SetupMartenForHost(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment,
        Action<StoreOptions> configureStore
    )
    {
        services
            .AddMarten(options =>
            {
                HostStore.Configure(options);
                configureStore(options);

                // Locally the store patches itself as it goes; elsewhere it changes nothing and the DbMigrator has
                // applied the same configuration before this version started.
                options.AutoCreateSchemaObjects = DatabaseStartup.SchemaCreation(
                    configuration,
                    environment
                );
            })
            // The data source registered by AddDataSource: one pool for Marten, Wolverine's message store (built
            // from Marten's) and the host's own SQL - not one each.
            .UseNpgsqlDataSource()
            // One node runs the async projections at a time; another takes over when it stops.
            .AddAsyncDaemon(DaemonMode.HotCold)
            .IntegrateWithWolverine(x =>
                x.MessageStorageSchemaName = HostStore.MessageStorageSchema
            );

        services.AddHostDatabaseMigrations();
    }
}
