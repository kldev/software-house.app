using System.Net;
using System.Text.Json;
using SoftHouse.IntegrationTests.Shared;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.Sales.Application.RegisterClient;
using SoftHouse.Sales.Domain.ValueObjects;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Sales.Clients;

/// <summary>Registering and listing clients over HTTP: endpoint, handler, database, projection.</summary>
public sealed class ClientsTests(SalesHostFixture fixture) : IClassFixture<SalesHostFixture>
{
    private const string Path = "/api/sales/clients";

    [Fact]
    public async Task Registered_client_appears_on_the_list()
    {
        var seller = TestUser.With(Roles.Sales);
        using var client = fixture.Host.CreateClientFor(seller);

        var response = await client.PostAsJsonAsync(
            Path,
            new
            {
                name = " Acme  Robotics ",
                taxId = "pl 000-000-00-00",
                industry = "Manufacturing",
            }
        );

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var registered = await ReadAsync(response);
        Assert.Equal(
            seller.OrganizationId.Value,
            registered.GetProperty("organizationId").GetGuid()
        );
        Assert.Equal(seller.Id, registered.GetProperty("registeredBy").GetProperty("id").GetGuid());

        await Eventually.AssertAsync(async () =>
        {
            var row = Assert.Single(await ListAsync(client));
            Assert.Equal(
                registered.GetProperty("clientId").GetGuid(),
                row.GetProperty("id").GetGuid()
            );
            Assert.Equal("Acme Robotics", row.GetProperty("name").GetString());
            Assert.Equal("PL0000000000", row.GetProperty("taxId").GetString());
            Assert.Equal("Manufacturing", row.GetProperty("industry").GetString());
        });
    }

    [Fact]
    public async Task A_name_or_tax_id_already_used_is_a_conflict()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        await RegisterAsync(client, "Acme", "0000000000");

        await AssertConflictAsync(
            await client.PostAsJsonAsync(Path, new { name = "ACME" }),
            RegisterClientHandler.NameTakenMessage
        );
        await AssertConflictAsync(
            await client.PostAsJsonAsync(Path, new { name = "Other", taxId = "000-000-00-00" }),
            RegisterClientHandler.TaxIdTakenMessage
        );
        // The refused request reserved nothing.
        await RegisterAsync(client, "Other");
    }

    [Fact]
    public async Task Of_simultaneous_requests_one_wins_and_the_rest_get_the_usual_conflict()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));

        // ReSharper disable once AccessToDisposedClosure - every request is awaited before the client is disposed
        var responses = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => client.PostAsJsonAsync(Path, new { name = "Acme" }))
        );

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        foreach (var refused in responses.Where(r => r.StatusCode != HttpStatusCode.Created))
            await AssertConflictAsync(refused, RegisterClientHandler.NameTakenMessage);
    }

    [Fact]
    public async Task Another_organization_neither_sees_the_client_nor_is_blocked_by_it()
    {
        using var ours = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        using var theirs = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        var ourId = await RegisterAsync(ours, "Acme", "0000000000");
        var theirId = await RegisterAsync(theirs, "Acme", "0000000000");

        // Theirs came later, so once it is listed the projection has passed ours too.
        await Eventually.AssertAsync(async () =>
            Assert.Equal(
                theirId,
                Assert.Single(await ListAsync(theirs)).GetProperty("id").GetGuid()
            )
        );
        Assert.Equal(ourId, Assert.Single(await ListAsync(ours)).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task List_is_by_name_in_pages()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        foreach (var name in new[] { "Cedar", "Aspen", "Birch" })
            await RegisterAsync(client, name);

        await Eventually.AssertAsync(async () => Assert.Equal(3, (await ListAsync(client)).Count));

        var first = await client.GetFromJsonAsync<JsonElement>($"{Path}?page=1&size=2");
        var second = await client.GetFromJsonAsync<JsonElement>($"{Path}?page=2&size=2");
        Assert.Equal(["Aspen", "Birch"], Names(first));
        Assert.True(first.GetProperty("hasMore").GetBoolean());
        Assert.Equal(["Cedar"], Names(second));
        Assert.False(second.GetProperty("hasMore").GetBoolean());
    }

    [Fact]
    public async Task Invalid_fields_are_all_reported_at_once()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));

        var response = await client.PostAsJsonAsync(Path, new { taxId = "12" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            [ClientName.RequiredMessage, TaxId.InvalidMessage],
            (await ReadAsync(response))
                .GetProperty("validationErrors")
                .EnumerateArray()
                .Select(e => e.GetString())
        );
    }

    [Theory]
    [InlineData(Roles.SalesManager, HttpStatusCode.Created)]
    [InlineData(Roles.ProjectManager, HttpStatusCode.Forbidden)]
    [InlineData(Roles.Developer, HttpStatusCode.Forbidden)]
    public async Task Only_sales_roles_register_clients(string role, HttpStatusCode expected)
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(role));

        var response = await client.PostAsJsonAsync(Path, new { name = "Acme" });

        Assert.Equal(expected, response.StatusCode);
    }

    private static async Task<Guid> RegisterAsync(
        HttpClient client,
        string name,
        string? taxId = null
    )
    {
        var response = await client.PostAsJsonAsync(Path, new { name, taxId });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadAsync(response)).GetProperty("clientId").GetGuid();
    }

    private static async Task<IReadOnlyList<JsonElement>> ListAsync(HttpClient client) =>
        [
            .. (await client.GetFromJsonAsync<JsonElement>(Path))
                .GetProperty("content")
                .EnumerateArray(),
        ];

    private static IEnumerable<string?> Names(JsonElement slice) =>
        slice
            .GetProperty("content")
            .EnumerateArray()
            .Select(c => c.GetProperty("name").GetString());

    private static async Task AssertConflictAsync(HttpResponseMessage response, string message)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await ReadAsync(response);
        Assert.Equal(nameof(ConflictException), problem.GetProperty("type").GetString());
        Assert.Equal(message, problem.GetProperty("detail").GetString());
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();
}
