using JasperFx;
using Weasel.Core;
using Weasel.Core.Migrations;

namespace SoftHouse.Hosting.Database;

/// <summary>
/// Everything a Weasel database is configured with - a Marten store with its documents, event store, projections and
/// their EF Core tables - brought in line in one patch. Only CreateOrUpdate: new objects and compatible changes,
/// never a drop; a change that needs one fails here, not in production traffic.
/// </summary>
public sealed class WeaselDatabaseMigration(string name, IDatabase database) : IDatabaseMigration
{
    public string Name => name;

    public async Task<string?> PendingAsync(CancellationToken ct)
    {
        var migration = await database.CreateMigrationAsync(ct);
        if (migration.Difference == SchemaPatchDifference.None)
            return null;

        await using var writer = new StringWriter();
        migration.WriteAllUpdates(writer, database.Migrator, AutoCreate.CreateOrUpdate);
        return writer.ToString();
    }

    public Task ApplyAsync(CancellationToken ct) =>
        database.ApplyAllConfiguredChangesToDatabaseAsync(AutoCreate.CreateOrUpdate, ct: ct);
}
