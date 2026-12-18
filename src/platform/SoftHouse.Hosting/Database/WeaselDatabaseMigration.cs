using JasperFx;
using Weasel.Core;
using Weasel.Core.Migrations;

namespace SoftHouse.Hosting.Database;

/// <summary>
/// Everything a Weasel database is configured with - a Marten store with its documents, event store, projections and
/// their EF Core tables - brought in line in one patch. CreateOrUpdate never drops a table, and a change that would need
/// it fails here, not in production traffic. It does drop a column or an index that a document table has and the code does
/// not know, so read the dry run before a release.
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
