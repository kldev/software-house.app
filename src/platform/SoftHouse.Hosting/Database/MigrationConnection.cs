using Microsoft.Extensions.Configuration;
using Npgsql;

namespace SoftHouse.Hosting.Database;

/// <summary>
/// The connection a release is applied with. Npgsql's default command timeout is 30 s and Weasel sends a store's
/// whole patch as one command, so one index over a large table can fail a release half way. The migrator alone gets
/// a long timeout (<see cref="CommandTimeoutKey"/>, 900 s by default).
/// </summary>
public static class MigrationConnection
{
    public const string CommandTimeoutKey = "Database:MigrationCommandTimeoutSeconds";

    private const int DefaultCommandTimeoutSeconds = 900;

    public static string WithCommandTimeout(string connectionString, IConfiguration configuration)
    {
        var seconds = configuration.GetValue<int?>(CommandTimeoutKey)
            ?? DefaultCommandTimeoutSeconds;
        if (seconds <= 0)
            throw new InvalidOperationException(
                $"{CommandTimeoutKey} must be a positive number of seconds (0 would wait forever)."
            );

        return new NpgsqlConnectionStringBuilder(connectionString)
        {
            CommandTimeout = seconds,
        }.ConnectionString;
    }
}
