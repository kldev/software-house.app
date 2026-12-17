using JasperFx;
using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using SoftHouse.Hosting.Database;
using Wolverine;
using Wolverine.Marten;

namespace SoftHouse.DbMigrator;

/// <summary>
/// Applies every database change of a release to the chosen hosts' databases and exits: the Marten store (documents,
/// event store, projections and their EF Core tables) and Wolverine's message storage. Exit code 0 when each database
/// matches this version - or only would, with --dry-run, which prints the pending SQL and changes nothing - and 1 when
/// anything failed. The only process that changes the schema outside a laptop.
/// </summary>
public static class Migrator
{
    private const string DryRunFlag = "--dry-run";

    public static async Task<int> RunAsync(string[] args)
    {
        var targets = MigrationTarget.From(args);
        if (targets is null)
        {
            Console.Error.WriteLine(MigrationTarget.Usage);
            return 1;
        }

        var dryRun = args.Contains(DryRunFlag);
        var hostArgs = args.Where(arg => arg != DryRunFlag).ToArray();

        foreach (var target in targets)
            if (await RunAsync(target, hostArgs, dryRun) != 0)
                return 1;

        return 0;
    }

    private static async Task<int> RunAsync(MigrationTarget target, string[] args, bool dryRun)
    {
        var builder = Host.CreateApplicationBuilder(args);

        var configured = builder.Configuration.GetConnectionString(target.ConnectionStringName);
        if (string.IsNullOrWhiteSpace(configured))
        {
            // On purpose no default: a migrator that quietly picks localhost changes the wrong database.
            Console.Error.WriteLine(
                $"ConnectionStrings:{target.ConnectionStringName} is required "
                    + $"(ConnectionStrings__{target.ConnectionStringName}) for --target {target.Name}."
            );
            return 1;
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

        using var host = builder.Build();
        var logger = host
            .Services.GetRequiredService<ILoggerFactory>()
            .CreateLogger($"SoftHouse.DbMigrator.{target.Name}");

        try
        {
            var changed = await host.Services.ApplyDatabaseMigrationsAsync(logger, dryRun);
            logger.LogInformation(
                dryRun
                    ? "{Target}: dry run, {Count} migration(s) pending, nothing applied"
                    : "{Target}: database up to date, {Count} migration(s) applied",
                target.Name,
                changed
            );
            return 0;
        }
        catch (Exception exception)
        {
            logger.LogCritical(exception, "{Target}: database migration failed", target.Name);
            return 1;
        }
    }
}
