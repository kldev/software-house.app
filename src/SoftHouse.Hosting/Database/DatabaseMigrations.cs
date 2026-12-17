using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Wolverine.Persistence.Durability;

namespace SoftHouse.Hosting.Database;

public static class DatabaseMigrations
{
    /// <summary>
    /// Everything a host's database needs, in the order it is applied: the Marten store (documents, event store,
    /// projections and their EF Core tables), then Wolverine's message storage. The same list for the host and for
    /// the DbMigrator. Expects Marten (integrated with Wolverine) to be registered.
    /// </summary>
    public static void AddHostDatabaseMigrations(this IServiceCollection services)
    {
        services.AddSingleton<IDatabaseMigration>(provider => new WeaselDatabaseMigration(
            "store (Marten: documents, events, projections)",
            provider.GetRequiredService<IDocumentStore>().Storage.Database
        ));
        services.AddSingleton<IDatabaseMigration>(provider => new MessageStoreMigration(
            provider.GetRequiredService<IMessageStore>()
        ));
    }

    /// <summary>
    /// Called by a host before it serves anything. Where it may change the schema it applies its migrations; where it
    /// may not, it refuses to start on a database that is behind it - a crash naming the migrator beats failing every
    /// request on a missing table.
    /// </summary>
    public static async Task PrepareDatabaseAsync(
        this IServiceProvider services,
        CancellationToken ct = default
    )
    {
        var configuration = services.GetRequiredService<IConfiguration>();
        var environment = services.GetRequiredService<IHostEnvironment>();
        var logger = services
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(DatabaseMigrations));

        if (DatabaseStartup.AppliesChanges(configuration, environment))
        {
            await services.ApplyDatabaseMigrationsAsync(logger, dryRun: false, ct);
            return;
        }

        var pending = new List<string>();
        foreach (var migration in services.GetServices<IDatabaseMigration>())
            if (await migration.PendingAsync(ct) is not null)
                pending.Add(migration.Name);

        if (pending.Count > 0)
            throw new InvalidOperationException(
                $"The database is behind this version ({string.Join(", ", pending)} pending) and "
                    + $"{DatabaseStartup.ApplyChangesKey} is off - run the DbMigrator first."
            );
    }

    /// <summary>Every registered migration, in registration order. Returns how many had something to do.</summary>
    public static async Task<int> ApplyDatabaseMigrationsAsync(
        this IServiceProvider services,
        ILogger logger,
        bool dryRun,
        CancellationToken ct = default
    )
    {
        var changed = 0;

        foreach (var migration in services.GetServices<IDatabaseMigration>())
        {
            var pending = await migration.PendingAsync(ct);
            if (pending is null)
            {
                logger.LogInformation("{Migration}: up to date", migration.Name);
                continue;
            }

            changed++;
            if (dryRun)
            {
                logger.LogInformation(
                    "{Migration}: pending, not applied (dry run){NewLine}{Pending}",
                    migration.Name,
                    Environment.NewLine,
                    pending
                );
                continue;
            }

            logger.LogInformation("{Migration}: applying", migration.Name);
            await migration.ApplyAsync(ct);

            // Trust, but check: a step that returns without doing its work would otherwise be reported as applied
            // and leave the release to fail on a missing table.
            if (await migration.PendingAsync(ct) is { } left)
                throw new InvalidOperationException(
                    $"{migration.Name} still has pending changes after applying:{Environment.NewLine}{left}"
                );

            logger.LogInformation("{Migration}: applied", migration.Name);
        }

        return changed;
    }
}
