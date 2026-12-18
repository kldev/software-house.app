using JasperFx;
using Weasel.Core.Migrations;
using Wolverine.Persistence.Durability;

namespace SoftHouse.Hosting.Database;

/// <summary>
/// Wolverine's durable inbox, outbox and node tables in <see cref="HostStore.MessageStorageSchema"/>. Wolverine
/// builds them on startup only where the host may change the schema; this is the step that creates them anywhere.
/// </summary>
public sealed class MessageStoreMigration(IMessageStore store) : IDatabaseMigration
{
    public string Name => $"{HostStore.MessageStorageSchema} (Wolverine inbox and outbox)";

    public async Task<string?> PendingAsync(CancellationToken ct)
    {
        // The PostgreSQL store is a Weasel database, so it can say exactly what it lacks.
        if (store is IDatabase database)
            return await new WeaselDatabaseMigration(Name, database).PendingAsync(ct);

        try
        {
            await store.Admin.AssertStorageProvisionedAsync(ct);
            return null;
        }
        catch (InvalidOperationException missing)
        {
            return missing.Message;
        }
    }

    // Explicitly CreateOrUpdate: without an argument the store follows AutoBuildMessageStorageOnStartup - None in
    // the migrator - and quietly applies nothing.
    public Task ApplyAsync(CancellationToken ct) =>
        store.Admin.MigrateAsync(AutoCreate.CreateOrUpdate);
}
