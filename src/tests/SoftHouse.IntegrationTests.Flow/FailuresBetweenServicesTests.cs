using System.Text.Json;
using Npgsql;
using SoftHouse.IntegrationTests.Shared;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Flow;

/// <summary>What happens to a message when something on its way fails: it waits, is tried again, or is put aside.</summary>
public sealed class FailuresBetweenServicesTests(TestInfrastructure infrastructure)
    : IClassFixture<TestInfrastructure>
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private static readonly TestUser User = TestUser.With(Roles.Sales, Roles.ProjectManager);

    [Fact]
    public async Task A_short_database_failure_is_tried_again()
    {
        var database = await DatabaseAsync(OperationsHost.Database);
        await using var sales = Sales(await DatabaseAsync(SalesHost.Database));
        await using var operations = Operations(database);
        using var seller = sales.CreateClientFor(User);
        using var manager = operations.CreateClientFor(User);
        // More than Marten tries by itself, so the message has to be handled again.
        await RefuseProjectsAsync(database, times: 6);

        var id = await seller.WinAsync("Acme");

        await AssertPlannedAsync(manager, id);
        Assert.Equal(0, await CountAsync(database, "wolverine_dead_letters"));
    }

    private SalesHost Sales(string database) => new(database, infrastructure, "Testing");

    private OperationsHost Operations(string database) => new(database, infrastructure, "Testing");

    /// <summary>The tests share the server, not the databases.</summary>
    private Task<string> DatabaseAsync(string name) =>
        infrastructure.CreateDatabaseAsync($"{name}_{Guid.NewGuid():N}");

    private static async Task AssertPlannedAsync(HttpClient manager, Guid id)
    {
        await Eventually.AssertAsync(
            async () =>
            {
                var project = await manager.GetFromJsonAsync<JsonElement>(
                    $"/api/delivery/projects/{id}"
                );
                Assert.Equal(260, project.GetProperty("budgetHours").GetDecimal());
            },
            Patience
        );
    }

    /// <summary>The database refuses a new project this many times. A sequence, because a rollback does not undo it.</summary>
    private static Task RefuseProjectsAsync(string database, int times) =>
        ExecuteAsync(
            database,
            $"""
            CREATE SEQUENCE events.refusals;
            CREATE FUNCTION events.refuse_project() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF nextval('events.refusals') <= {times} THEN
                    RAISE EXCEPTION 'The disk is busy' USING ERRCODE = '58030';
                END IF;
                RETURN NEW;
            END $$;
            CREATE TRIGGER refuse_projects BEFORE INSERT ON events.mt_events
                FOR EACH ROW WHEN (NEW.type = 'project_planned') EXECUTE FUNCTION events.refuse_project();
            """
        );

    private static async Task<long> CountAsync(string database, string table)
    {
        await using var source = NpgsqlDataSource.Create(database);
        await using var command = source.CreateCommand($"SELECT count(*) FROM messages.{table}");
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<int> ExecuteAsync(string database, string sql)
    {
        await using var source = NpgsqlDataSource.Create(database);
        await using var command = source.CreateCommand(sql);
        return await command.ExecuteNonQueryAsync();
    }
}
