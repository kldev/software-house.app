using System.Net;
using Microsoft.Extensions.Configuration;
using Npgsql;
using SoftHouse.DbMigrator;
using SoftHouse.Hosting.Database;
using SoftHouse.IntegrationTests.Shared.Hosts;

namespace SoftHouse.IntegrationTests.Persistence.Migrations;

/// <summary>
/// The DbMigrator on fresh databases of a real PostgreSQL, and the real hosts in Production on what it left: the
/// migrator and the host describe the same schema, and a host never starts on a database behind it.
/// </summary>
public sealed class DbMigratorTests(TestInfrastructure infrastructure)
    : IClassFixture<TestInfrastructure>
{
    private static readonly Dictionary<string, string?> MigratorOnly = new()
    {
        [DatabaseStartup.ApplyChangesKey] = "false",
    };

    [Fact]
    public async Task Sales_host_starts_in_production_on_a_database_the_migrator_prepared()
    {
        var sales = await infrastructure.CreateDatabaseAsync(NewName("sales"));

        Assert.Equal(
            0,
            await Migrator.RunAsync(["--target", "sales", $"--ConnectionStrings:Sales={sales}"])
        );

        await using var host = new SalesHost(sales, infrastructure, "Production", MigratorOnly);
        var ready = await host.CreateClient().GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
    }

    [Fact]
    public async Task Operations_host_starts_in_production_on_a_database_the_migrator_prepared()
    {
        var operations = await infrastructure.CreateDatabaseAsync(NewName("operations"));

        Assert.Equal(
            0,
            await Migrator.RunAsync([
                "--target=operations",
                $"--ConnectionStrings:Operations={operations}",
            ])
        );

        await using var host = new OperationsHost(
            operations,
            infrastructure,
            "Production",
            MigratorOnly
        );
        var ready = await host.CreateClient().GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
    }

    [Fact]
    public async Task Host_in_production_refuses_a_database_the_migrator_has_not_prepared()
    {
        var sales = await infrastructure.CreateDatabaseAsync(NewName("sales"));
        await using var host = new SalesHost(sales, infrastructure, "Production", MigratorOnly);

        var refused = Assert.Throws<InvalidOperationException>(() => host.CreateClient());

        Assert.Contains("run the DbMigrator first", refused.Message);
        Assert.Empty(await TablesAsync(sales, HostStore.MessageStorageSchema));
    }

    [Fact]
    public async Task All_migrates_both_databases_and_a_second_run_finds_nothing_to_do()
    {
        var sales = await infrastructure.CreateDatabaseAsync(NewName("sales"));
        var operations = await infrastructure.CreateDatabaseAsync(NewName("operations"));
        string[] args =
        [
            "--target",
            "all",
            $"--ConnectionStrings:Sales={sales}",
            $"--ConnectionStrings:Operations={operations}",
        ];

        Assert.Equal(0, await Migrator.RunAsync(args));
        var afterFirst = await TablesAsync(sales, HostStore.MessageStorageSchema);
        Assert.Equal(0, await Migrator.RunAsync(args));

        Assert.NotEmpty(afterFirst);
        Assert.Equal(afterFirst, await TablesAsync(sales, HostStore.MessageStorageSchema));
        Assert.NotEmpty(await TablesAsync(operations, HostStore.MessageStorageSchema));
    }

    [Fact]
    public async Task One_target_leaves_the_other_database_alone()
    {
        var sales = await infrastructure.CreateDatabaseAsync(NewName("sales"));
        var operations = await infrastructure.CreateDatabaseAsync(NewName("operations"));

        Assert.Equal(
            0,
            await Migrator.RunAsync([
                "--target",
                "operations",
                $"--ConnectionStrings:Sales={sales}",
                $"--ConnectionStrings:Operations={operations}",
            ])
        );

        Assert.Empty(await TablesAsync(sales, HostStore.MessageStorageSchema));
        Assert.NotEmpty(await TablesAsync(operations, HostStore.MessageStorageSchema));
    }

    [Fact]
    public async Task Dry_run_changes_nothing()
    {
        var sales = await infrastructure.CreateDatabaseAsync(NewName("sales"));

        Assert.Equal(
            0,
            await Migrator.RunAsync([
                "--target",
                "sales",
                "--dry-run",
                $"--ConnectionStrings:Sales={sales}",
            ])
        );

        Assert.Empty(await TablesAsync(sales, HostStore.MessageStorageSchema));
    }

    [Theory]
    [InlineData]
    [InlineData("--target")]
    [InlineData("--target", "crm")]
    public async Task Missing_or_unknown_target_fails_without_touching_anything(
        params string[] args
    )
    {
        Assert.Equal(1, await Migrator.RunAsync(args));
    }

    [Fact]
    public async Task Missing_connection_string_fails_instead_of_guessing_one()
    {
        Assert.Equal(1, await Migrator.RunAsync(["--target", "sales"]));
    }

    [Fact]
    public void Migration_connection_waits_900_seconds_by_default_and_refuses_zero()
    {
        var none = new ConfigurationBuilder().Build();
        var zero = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { [MigrationConnection.CommandTimeoutKey] = "0" }
            )
            .Build();

        var connection = MigrationConnection.WithCommandTimeout("Host=db;Database=x", none);

        Assert.Equal(900, new NpgsqlConnectionStringBuilder(connection).CommandTimeout);
        Assert.Throws<InvalidOperationException>(() =>
            MigrationConnection.WithCommandTimeout("Host=db;Database=x", zero)
        );
    }

    private static string NewName(string prefix) => $"{prefix}_{Guid.NewGuid():N}"[..30];

    private static async Task<List<string>> TablesAsync(string connectionString, string schema)
    {
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var command = dataSource.CreateCommand(
            "SELECT table_name FROM information_schema.tables WHERE table_schema = $1 ORDER BY 1"
        );
        command.Parameters.AddWithValue(schema);
        await using var reader = await command.ExecuteReaderAsync();
        var tables = new List<string>();
        while (await reader.ReadAsync())
            tables.Add(reader.GetString(0));
        return tables;
    }
}
