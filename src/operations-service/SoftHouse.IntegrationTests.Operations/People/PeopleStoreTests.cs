using Marten;
using Microsoft.Extensions.DependencyInjection;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.People.Application.AddPerson;
using SoftHouse.People.Application.RegisterOrganization;
using SoftHouse.People.Documents;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Security;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;
using Wolverine;

namespace SoftHouse.IntegrationTests.Operations.People;

/// <summary>Organizations and people in the database, through the module's commands on a real host.</summary>
public sealed class PeopleStoreTests(TestInfrastructure infrastructure)
    : IClassFixture<TestInfrastructure>
{
    [Fact]
    public async Task People_are_seen_only_in_their_own_organization()
    {
        await using var host = await HostAsync("people_walls");
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        await SendAsync(host, new RegisterOrganization(first, "First House"));
        await SendAsync(host, new RegisterOrganization(second, "Second House"));
        var ada = Adding(first, "ada Example");
        var bob = Adding(first, "Bob Example");
        var cid = Adding(second, "Cid Example");
        foreach (var command in new[] { bob, cid, ada })
            await SendAsync(host, command);

        using var scope = host.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<IUserSnapshotRepository>();

        var listed = await users.ListUsersAsync(OrganizationId.From(first), CancellationToken.None);
        Assert.Equal([ada.PersonId, bob.PersonId], listed.Select(user => user.Id));
        Assert.Equal([Roles.Developer], listed[0].Roles);
        Assert.Null(
            await users.GetUserAsync(
                cid.PersonId,
                OrganizationId.From(first),
                CancellationToken.None
            )
        );
        Assert.NotNull(
            await users.GetUserAsync(
                cid.PersonId,
                OrganizationId.From(second),
                CancellationToken.None
            )
        );
    }

    [Fact]
    public async Task Somebody_saved_before_people_could_be_blocked_is_not_blocked()
    {
        await using var host = await HostAsync("people_old");
        var organization = Guid.NewGuid();
        await SendAsync(host, new RegisterOrganization(organization, "First House"));
        var ada = Adding(organization, "Ada Example");
        await SendAsync(host, ada);
        await using (
            var session = host.Services.GetRequiredService<IDocumentStore>().LightweightSession()
        )
        {
            session.QueueSqlCommand("update people.mt_doc_person set data = data - 'IsBlocked'");
            await session.SaveChangesAsync();
            var left = await session.QueryAsync<bool>(
                "select data -> 'IsBlocked' is not null from people.mt_doc_person"
            );
            Assert.False(Assert.Single(left));
        }

        using var scope = host.Services.CreateScope();
        var listed = await scope
            .ServiceProvider.GetRequiredService<IUserSnapshotRepository>()
            .ListUsersAsync(OrganizationId.From(organization), CancellationToken.None);

        Assert.False(Assert.Single(listed).IsBlocked);
    }

    [Fact]
    public async Task An_id_is_used_once_and_the_organization_has_to_exist()
    {
        await using var host = await HostAsync("people_rules");
        var organization = Guid.NewGuid();
        await SendAsync(host, new RegisterOrganization(organization, "First House"));
        var ada = Adding(organization, "Ada Example");
        await SendAsync(host, ada);

        var taken = await Assert.ThrowsAsync<ConflictException>(() => SendAsync(host, ada));
        Assert.Equal(AddPersonHandler.ExistsMessage, taken.Message);
        taken = await Assert.ThrowsAsync<ConflictException>(() =>
            SendAsync(host, new RegisterOrganization(organization, "Again"))
        );
        Assert.Equal(RegisterOrganizationHandler.ExistsMessage, taken.Message);
        await Assert.ThrowsAsync<NotFoundException>(() =>
            SendAsync(host, Adding(Guid.NewGuid(), "Cid Example"))
        );
    }

    [Fact]
    public async Task The_demo_people_are_added_once_and_a_change_survives_the_next_start()
    {
        var database = await infrastructure.CreateDatabaseAsync("people_demo");
        await using (var first = Host(database, OperationsHost.WithDemoPeople))
        {
            _ = first.CreateClient();
            await using var session = first
                .Services.GetRequiredService<IDocumentStore>()
                .LightweightSession();
            Assert.Equal(2, await session.Query<Organization>().CountAsync());
            Assert.Equal(8, await session.Query<Person>().CountAsync());
            var dev = await session.LoadAsync<Person>(DemoUsers.Dev.Id);
            session.Update(dev! with { DisplayName = "Dev Renamed" });
            await session.SaveChangesAsync();
        }

        await using var second = Host(database, OperationsHost.WithDemoPeople);
        _ = second.CreateClient();

        await using var after = second.Services.GetRequiredService<IDocumentStore>().QuerySession();
        Assert.Equal(8, await after.Query<Person>().CountAsync());
        Assert.Equal("Dev Renamed", (await after.LoadAsync<Person>(DemoUsers.Dev.Id))!.DisplayName);
    }

    [Fact]
    public async Task Without_the_seed_there_is_nobody()
    {
        await using var host = await HostAsync("people_nobody");
        using var manager = host.CreateClientFor(TestUser.With(Roles.ProjectManager));

        var people = await manager.GetFromJsonAsync<object[]>("/api/delivery/people");

        Assert.Empty(people!);
    }

    private static AddPerson Adding(Guid organizationId, string name) =>
        new(
            Guid.NewGuid(),
            organizationId,
            name,
            $"{Guid.NewGuid():N}@example.com",
            [Roles.Developer],
            OpenAccount: false
        );

    private async Task<OperationsHost> HostAsync(string database)
    {
        var host = Host(await infrastructure.CreateDatabaseAsync(database));
        _ = host.CreateClient();
        return host;
    }

    private OperationsHost Host(
        string database,
        IReadOnlyDictionary<string, string?>? settings = null
    ) => new(database, infrastructure, "Testing", settings);

    private static async Task SendAsync(OperationsHost host, object command)
    {
        await using var scope = host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(command);
    }
}
