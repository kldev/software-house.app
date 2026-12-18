using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace SoftHouse.Hosting.Database;

public static class SetupDataSource
{
    private const string ConnectionStringName = "Postgres";

    /// <summary>
    /// One pool per host: Marten, Wolverine's message store (built from Marten's) and the host's own SQL all use
    /// this data source, not one each.
    /// </summary>
    public static void AddDataSource(this IServiceCollection services) =>
        services.AddSingleton(sp =>
        {
            var connectionString = sp.GetRequiredService<IConfiguration>()
                .GetConnectionString(ConnectionStringName)
                ?? throw new InvalidOperationException(
                    $"ConnectionStrings:{ConnectionStringName} is not configured."
                );
            return NpgsqlDataSource.Create(connectionString);
        });
}
