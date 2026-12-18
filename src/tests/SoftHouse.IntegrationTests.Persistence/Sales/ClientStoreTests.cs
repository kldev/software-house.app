using JasperFx;
using Marten;
using Marten.Exceptions;
using SoftHouse.Hosting.Database;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.Sales;
using SoftHouse.Sales.Documents;
using SoftHouse.Sales.Domain;
using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.Sales.Events;
using SoftHouse.Sales.Infrastructure.Persistence;
using SoftHouse.SharedKernel.Snapshots;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.IntegrationTests.Persistence.Sales;

/// <summary>Clients in the real store of Sales.Api, without the host: what only the database can promise.</summary>
public sealed class ClientStoreTests(TestInfrastructure infrastructure)
    : IClassFixture<TestInfrastructure>
{
    private static readonly OrganizationId Ours = OrganizationId.New();

    [Theory]
    [InlineData("Acme", "11111", "ACME", "22222")]
    [InlineData("Acme", "11111", "Other", "111-11")]
    public async Task Of_two_that_both_passed_the_check_the_index_lets_one_through(
        string firstName,
        string firstTaxId,
        string secondName,
        string secondTaxId
    )
    {
        await using var store = await CreateStoreAsync();
        await using var first = store.LightweightSession();
        await using var second = store.LightweightSession();
        await ReserveAfterCheckAsync(first, Ours, firstName, firstTaxId);
        await ReserveAfterCheckAsync(second, Ours, secondName, secondTaxId);

        await first.SaveChangesAsync();
        var refused = await Assert.ThrowsAsync<DocumentAlreadyExistsException>(() =>
            second.SaveChangesAsync()
        );

        Assert.Equal(typeof(ClientReservation), refused.DocumentType);
        // All or nothing: the loser's other key is still free.
        await using var query = store.QuerySession();
        Assert.Equal(2, await query.Query<ClientReservation>().CountAsync());
    }

    [Fact]
    public async Task Another_organization_may_use_the_same_name_and_tax_id()
    {
        await using var store = await CreateStoreAsync();
        await using var session = store.LightweightSession();
        await ReserveAfterCheckAsync(session, Ours, "Acme", "11111");
        await session.SaveChangesAsync();

        await ReserveAfterCheckAsync(session, OrganizationId.New(), "Acme", "11111");
        await session.SaveChangesAsync();

        Assert.Equal(4, await session.Query<ClientReservation>().CountAsync());
    }

    [Fact]
    public async Task Client_is_rebuilt_from_its_stream()
    {
        await using var store = await CreateStoreAsync();
        await using var session = store.LightweightSession();
        var registered = new ClientRegistered(
            Guid.NewGuid(),
            Ours.Value,
            "Acme",
            "11111",
            Industry.Logistics,
            new UserRef(Guid.NewGuid(), "Test Seller"),
            DateTimeOffset.UtcNow
        );
        session.Events.StartStream<Client>(registered.ClientId, registered);
        await session.SaveChangesAsync();

        var client = await session.Events.AggregateStreamAsync<Client>(registered.ClientId);

        Assert.NotNull(client);
        Assert.Equal(registered.ClientId, client.Id);
        Assert.Equal(Ours, client.OrganizationId);
        Assert.Equal("Acme", client.Name.Value);
        Assert.Equal("11111", client.TaxId?.Value);
        Assert.Equal(Industry.Logistics, client.Industry);
    }

    [Fact]
    public async Task A_change_does_not_bring_back_a_contact_removed_meanwhile()
    {
        await using var store = await CreateStoreAsync();
        var jo = new ClientContact(
            Guid.NewGuid(),
            Ours.Value,
            Guid.NewGuid(),
            "Jo Example",
            "jo@example.com",
            null
        );
        await using var setup = store.LightweightSession();
        setup.Insert(jo);
        await setup.SaveChangesAsync();

        await using var changing = store.LightweightSession();
        var read = await changing.LoadAsync<ClientContact>(jo.Id);
        Assert.Equal(jo, read);
        await using var removing = store.LightweightSession();
        removing.Delete(jo);
        await removing.SaveChangesAsync();
        changing.Update(jo with { Name = "Jo Sample" });

        // What ChangeClientContactHandler retries on.
        await Assert.ThrowsAsync<NonExistentDocumentException>(() => changing.SaveChangesAsync());
        await using var query = store.QuerySession();
        Assert.Null(await query.LoadAsync<ClientContact>(jo.Id));
    }

    private static async Task ReserveAfterCheckAsync(
        IDocumentSession session,
        OrganizationId organizationId,
        string name,
        string taxId
    )
    {
        var reservations = new ClientReservations(session);
        var clientName = ClientName.Create(name);
        var clientTaxId = TaxId.Create(taxId);

        var taken = await reservations.FindTakenAsync(
            organizationId,
            clientName,
            clientTaxId,
            CancellationToken.None
        );
        Assert.False(taken.Name || taken.TaxId);
        reservations.Reserve(organizationId, ClientId.New(), clientName, clientTaxId);
    }

    private async Task<DocumentStore> CreateStoreAsync()
    {
        var connectionString = await infrastructure.CreateDatabaseAsync(
            $"clients_{Guid.NewGuid():N}"
        );
        var store = DocumentStore.For(options =>
        {
            HostStore.Configure(options);
            SalesModule.ConfigureMarten(options);
            options.Connection(connectionString);
        });
        await store.Storage.ApplyAllConfiguredChangesToDatabaseAsync();
        return store;
    }
}
