namespace SoftHouse.Hosting.Database;

/// <summary>
/// One database change of a release. Applied by the DbMigrator, and by a host itself only where
/// <see cref="DatabaseStartup.ApplyChangesKey"/> allows it. Applying twice is a no-op.
/// </summary>
public interface IDatabaseMigration
{
    /// <summary>Short and stable - it names the step in the log.</summary>
    string Name { get; }

    /// <summary>What applying would do - SQL where there is any - or null when nothing is pending.</summary>
    Task<string?> PendingAsync(CancellationToken ct);

    Task ApplyAsync(CancellationToken ct);
}
