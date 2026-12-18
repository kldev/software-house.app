using Marten;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Weasel.Postgresql;
using Wolverine.RDBMS;
using Wolverine.Runtime;

namespace SoftHouse.IntegrationTests.Shared.Hosts;

public static class OneConnectionPool
{
    /// <summary>
    /// Marten, Wolverine's message store and the host's own SQL share one data source. With a pool each, a host would
    /// open a multiple of the "Maximum Pool Size" its connection string promises.
    /// </summary>
    public static void AssertIn(IServiceProvider services)
    {
        var own = Assert.Single(services.GetServices<NpgsqlDataSource>());

        var marten = services.GetRequiredService<IDocumentStore>().Storage.Database;
        Assert.Same(own, Assert.IsAssignableFrom<PostgresqlDatabase>(marten).DataSource);

        var wolverine = services.GetRequiredService<IWolverineRuntime>().Storage;
        Assert.Same(own, Assert.IsAssignableFrom<IMessageDatabase>(wolverine).DataSource);
    }
}
