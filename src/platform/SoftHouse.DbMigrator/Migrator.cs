using SoftHouse.Hosting.Database;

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
            await Console.Error.WriteLineAsync(MigrationTarget.Usage);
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
        using var host = await MigrationHost.BuildAsync(target, args);
        if (host is null)
            return 1;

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
