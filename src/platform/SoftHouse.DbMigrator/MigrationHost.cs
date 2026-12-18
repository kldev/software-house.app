using JasperFx;
using Marten;
using Npgsql;
using SoftHouse.Hosting.Database;
using Wolverine;
using Wolverine.Marten;

namespace SoftHouse.DbMigrator;

/// <summary>A host's store and message storage, on its database. Never started: only its services are used.</summary>
internal static class MigrationHost
{
    /// <returns>Null when the connection string is missing, which is then said on the error output.</returns>
    public static async Task<IHost?> BuildAsync(
        MigrationTarget target,
        string[] args,
        Action<HostApplicationBuilder>? configure = null
    )
    {
        var builder = Host.CreateApplicationBuilder(args);

        var configured = builder.Configuration.GetConnectionString(target.ConnectionStringName);
        if (string.IsNullOrWhiteSpace(configured))
        {
            // On purpose no default: a migrator that quietly picks localhost changes the wrong database.
            await Console.Error.WriteLineAsync(
                $"ConnectionStrings:{target.ConnectionStringName} is required "
                    + $"(ConnectionStrings__{target.ConnectionStringName}) for --target {target.Name}."
            );
            return null;
        }

        var connectionString = MigrationConnection.WithCommandTimeout(
            configured,
            builder.Configuration
        );
        builder.Services.AddSingleton(NpgsqlDataSource.Create(connectionString));

        // The same store the host runs on, built from the same description. It changes nothing by itself - every
        // change goes through the migrations, so a dry run really is dry.
        builder
            .Services.AddMarten(options =>
            {
                HostStore.Configure(options);
                target.ConfigureStore(options);
                options.AutoCreateSchemaObjects = AutoCreate.None;
            })
            .UseNpgsqlDataSource()
            .IntegrateWithWolverine(x =>
                x.MessageStorageSchemaName = HostStore.MessageStorageSchema
            );

        // Only for its message store: no transport, no handler, and the host is never started.
        builder.UseWolverine(options => options.AutoBuildMessageStorageOnStartup = AutoCreate.None);

        builder.Services.AddHostDatabaseMigrations();
        configure?.Invoke(builder);
        return builder.Build();
    }
}
