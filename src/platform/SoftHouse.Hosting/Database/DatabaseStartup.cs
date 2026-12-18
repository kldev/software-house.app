using JasperFx;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace SoftHouse.Hosting.Database;

/// <summary>
/// Whether a host brings the database up to date itself or leaves that to the DbMigrator. One switch for both
/// hosts: <c>Database:ApplyChangesOnStartup</c>.
/// </summary>
public static class DatabaseStartup
{
    public const string ApplyChangesKey = "Database:ApplyChangesOnStartup";

    /// <summary>Where a missing setting means "yes": a laptop, the compose stack, the tests.</summary>
    private static readonly string[] SelfMigratingEnvironments =
    [
        "Development",
        "docker",
        "Testing",
    ];

    /// <summary>The setting when it is there; otherwise yes only in the local environments.</summary>
    public static bool AppliesChanges(IConfiguration configuration, IHostEnvironment environment) =>
        configuration.GetValue<bool?>(ApplyChangesKey)
        ?? SelfMigratingEnvironments.Contains(environment.EnvironmentName, StringComparer.Ordinal);

    /// <summary>What Marten and Wolverine may do to the schema on their own.</summary>
    public static AutoCreate SchemaCreation(
        IConfiguration configuration,
        IHostEnvironment environment
    ) => AppliesChanges(configuration, environment) ? AutoCreate.CreateOrUpdate : AutoCreate.None;
}
