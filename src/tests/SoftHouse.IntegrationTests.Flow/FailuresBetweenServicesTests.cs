using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SoftHouse.Delivery.Contracts;
using SoftHouse.IntegrationTests.Shared;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.SharedKernel.Security;
using Wolverine;
using Wolverine.Persistence.Durability;

namespace SoftHouse.IntegrationTests.Flow;

/// <summary>What happens to a message when something on its way fails: it waits, is tried again, or is put aside.</summary>
public sealed class FailuresBetweenServicesTests(TestInfrastructure infrastructure)
    : IClassFixture<TestInfrastructure>
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private static readonly TestUser User = TestUser.With(Roles.Sales, Roles.ProjectManager);

    [Fact]
    public async Task A_sale_made_without_the_broker_waits_for_it()
    {
        var salesDatabase = await DatabaseAsync(SalesHost.Database);
        await using var sales = Sales(salesDatabase);
        await using var operations = Operations(await DatabaseAsync(OperationsHost.Database));
        using var seller = sales.CreateClientFor(User);
        using var manager = operations.CreateClientFor(User);

        await infrastructure.StopBrokerAsync();
        Guid id;
        try
        {
            id = await seller.WinAsync("Acme");
            Assert.Equal(1, await CountAsync(salesDatabase, "wolverine_outgoing_envelopes"));
        }
        finally
        {
            await infrastructure.StartBrokerAsync();
        }

        await AssertPlannedAsync(manager, id);
    }

    [Fact]
    public async Task A_message_left_by_a_dead_host_is_sent_by_the_next_one()
    {
        var salesDatabase = await DatabaseAsync(SalesHost.Database);
        await using var operations = Operations(await DatabaseAsync(OperationsHost.Database));
        using var manager = operations.CreateClientFor(User);

        Guid id;
        await using (var sales = Sales(salesDatabase))
        {
            using var seller = sales.CreateClientFor(User);
            await infrastructure.StopBrokerAsync();
            try
            {
                id = await seller.WinAsync("Acme");
            }
            catch
            {
                await infrastructure.StartBrokerAsync();
                throw;
            }
        }
        await infrastructure.StartBrokerAsync();
        // A host that is stopped gives its messages back; one that is killed leaves them under its own number.
        Assert.Equal(
            1,
            await ExecuteAsync(
                salesDatabase,
                "UPDATE messages.wolverine_outgoing_envelopes SET owner_id = 4711"
            )
        );

        await using var next = Sales(salesDatabase);
        using var _ = next.CreateClientFor(User);

        await AssertPlannedAsync(manager, id);
    }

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

    [Fact]
    public async Task A_message_that_keeps_failing_is_put_aside_and_can_be_replayed()
    {
        var database = await DatabaseAsync(OperationsHost.Database);
        await using var sales = Sales(await DatabaseAsync(SalesHost.Database));
        await using var operations = Operations(database);
        using var seller = sales.CreateClientFor(User);
        using var manager = operations.CreateClientFor(User);
        await RefuseProjectsAsync(database, times: int.MaxValue);

        var id = await seller.WinAsync("Acme");
        await AssertPutAsideAsync(database);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await manager.GetAsync($"/api/delivery/projects/{id}")).StatusCode
        );

        await ExecuteAsync(database, "DROP TRIGGER refuse_projects ON events.mt_events");
        await operations
            .Services.GetRequiredService<IMessageStore>()
            .DeadLetters.MarkDeadLetterEnvelopesAsReplayableAsync();

        await AssertPlannedAsync(manager, id);
        Assert.Equal(0, await CountAsync(database, "wolverine_dead_letters"));
    }

    [Fact]
    public async Task A_message_that_makes_no_sense_is_put_aside_by_the_host_that_got_it()
    {
        var salesDatabase = await DatabaseAsync(SalesHost.Database);
        var operationsDatabase = await DatabaseAsync(OperationsHost.Database);
        await using var sales = Sales(salesDatabase);
        await using var operations = Operations(operationsDatabase);
        using var seller = sales.CreateClientFor(User);
        using var manager = operations.CreateClientFor(User);

        await using (var scope = operations.Services.CreateAsyncScope())
            await scope
                .ServiceProvider.GetRequiredService<IMessageBus>()
                .PublishAsync(AboutUnknownSale());

        await AssertPutAsideAsync(salesDatabase);
        Assert.Equal(0, await CountAsync(operationsDatabase, "wolverine_dead_letters"));
        // It does not stand in the way of the next ones.
        await AssertPlannedAsync(manager, await seller.WinAsync("Acme"));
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

    private static Task AssertPutAsideAsync(string database) =>
        Eventually.AssertAsync(
            async () => Assert.Equal(1, await CountAsync(database, "wolverine_dead_letters")),
            Patience
        );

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

    private static ProjectBudgetThresholdReached AboutUnknownSale() =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            User.OrganizationId.Value,
            "Online shop",
            80,
            220,
            260,
            DateTimeOffset.UtcNow
        );
}
