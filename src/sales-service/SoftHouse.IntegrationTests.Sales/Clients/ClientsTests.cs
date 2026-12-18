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
    public async Task List_is_ordered_as_asked_also_across_pages()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        // By the number in the documents Technology would come first; by its name it is the last.
        await RegisterAsync(client, "Cedar", industry: "Technology");
        await RegisterAsync(client, "Aspen");
        await RegisterAsync(client, "Dune", industry: "Education");
        await RegisterAsync(client, "Birch", industry: "Education");

        await Eventually.AssertAsync(async () =>
            Assert.Equal(["Aspen", "Birch", "Cedar", "Dune"], Names(await GetAsync(client, "")))
        );

        Assert.Equal(
            ["Dune", "Cedar", "Birch", "Aspen"],
            Names(await GetAsync(client, "?descending=true"))
        );
        Assert.Equal(
            ["Birch", "Dune", "Cedar", "Aspen"],
            Names(await GetAsync(client, "?sort=Industry"))
        );
        Assert.Equal(
            ["Cedar", "Birch", "Dune", "Aspen"],
            Names(await GetAsync(client, "?sort=Industry&descending=true"))
        );
        Assert.Equal(
            ["Cedar", "Aspen", "Dune", "Birch"],
            Names(await GetAsync(client, "?sort=Since"))
        );
        Assert.Equal(
            ["Aspen", "Cedar"],
            Names(await GetAsync(client, "?sort=Since&descending=true&page=2&size=2"))
        );
        Assert.Equal(
            ["Dune"],
            Names(await GetAsync(client, "?sort=Industry&industry=Education&page=2&size=1"))
        );
    }

    [Fact]
    public async Task List_is_searched_and_filtered_by_industry()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        await RegisterAsync(client, "Aspen Mill", "PL 111-222-33", "Manufacturing");
        await RegisterAsync(client, "Birch Mill", "PL 444-555-66", "Manufacturing");
        await RegisterAsync(client, "Cedar Mill", null, "Retail");
        await RegisterAsync(client, "Dune 100%", null, "Manufacturing");
        await RegisterAsync(client, "Elm_Back\\slash");

        await Eventually.AssertAsync(async () =>
            Assert.Equal(5, Names(await GetAsync(client, "")).Count())
        );

        Assert.Equal(
            ["Aspen Mill", "Birch Mill", "Cedar Mill"],
            Names(await GetAsync(client, "?search=mILL"))
        );
        Assert.Equal(
            ["Aspen Mill", "Birch Mill"],
            Names(await GetAsync(client, "?search=mill&industry=Manufacturing"))
        );
        var second = await GetAsync(client, "?search=mill&industry=Manufacturing&page=2&size=1");
        Assert.Equal(["Birch Mill"], Names(second));
        Assert.False(second.GetProperty("hasMore").GetBoolean());
        Assert.Equal(["Aspen Mill"], Names(await GetAsync(client, "?search=111-22")));
        // Wildcards of SQL are ordinary characters.
        Assert.Equal(["Dune 100%"], Names(await GetAsync(client, "?search=%25")));
        Assert.Equal(["Elm_Back\\slash"], Names(await GetAsync(client, "?search=_")));
        Assert.Equal(["Elm_Back\\slash"], Names(await GetAsync(client, "?search=%5C")));
        Assert.Empty(Names(await GetAsync(client, "?search=-")));
        // Nothing to look for: everybody.
        Assert.Equal(5, Names(await GetAsync(client, "?search=%20%20")).Count());
        Assert.Equal(5, Names(await GetAsync(client, "?search=%00")).Count());
        Assert.Empty(Names(await GetAsync(client, $"?search={new string('a', 3_000)}")));
    }

    [Fact]
    public async Task Suggestions_are_the_25_newest_and_the_rest_is_found_by_typing()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        using var other = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        await RegisterAsync(other, "Somebody else's Oak");
        var ids = new List<Guid> { await RegisterAsync(client, "Oak", "PL 777-888-99") };
        for (var i = 1; i <= 26; i++)
            ids.Add(await RegisterAsync(client, $"Big Oak {i:00}"));

        await Eventually.AssertAsync(async () =>
            Assert.Equal(27, Names(await GetAsync(client, "?size=200")).Count())
        );

        var newest = await GetAsync(client, "/suggestions");
        // Newest first is by id; two ids of one millisecond are in no particular order.
        Assert.Equal(
            ids.OrderByDescending(id => id.ToString(), StringComparer.Ordinal).Take(25),
            newest
                .GetProperty("content")
                .EnumerateArray()
                .Select(c => c.GetProperty("id").GetGuid())
        );
        Assert.True(newest.GetProperty("hasMore").GetBoolean());

        // The oldest, and by the alphabet behind 26 others that contain its name: still the first.
        var typed = await GetAsync(client, "/suggestions?search=oak");
        Assert.Equal(25, Names(typed).Count());
        Assert.Equal("Oak", Names(typed).First());
        Assert.True(typed.GetProperty("hasMore").GetBoolean());

        var middle = await GetAsync(client, "/suggestions?search=G%20OAK%2001");
        Assert.Equal(["Big Oak 01"], Names(middle));
        Assert.False(middle.GetProperty("hasMore").GetBoolean());
        Assert.Equal(["Oak"], Names(await GetAsync(client, "/suggestions?search=777-888")));
    }

    [Fact]
    public async Task Invalid_fields_are_all_reported_at_once()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));

        var response = await client.PostAsJsonAsync(Path, new { taxId = "12" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ReadAsync(response);
        Assert.Equal(
            [ClientName.RequiredMessage, TaxId.InvalidMessage],
            problem.GetProperty("validationErrors").EnumerateArray().Select(e => e.GetString())
        );
        // Under the names of the request, for a form that shows each beside its field.
        var fields = problem.GetProperty("fieldErrors");
        Assert.Equal(["name", "taxId"], fields.EnumerateObject().Select(field => field.Name));
        Assert.Equal(TaxId.InvalidMessage, fields.GetProperty("taxId")[0].GetString());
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
        string? taxId = null,
        string? industry = null
    )
    {
        var response = await client.PostAsJsonAsync(
            Path,
            new
            {
                name,
                taxId,
                industry,
            }
        );
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadAsync(response)).GetProperty("clientId").GetGuid();
    }

    private static async Task<IReadOnlyList<JsonElement>> ListAsync(HttpClient client) =>
        [
            .. (await client.GetFromJsonAsync<JsonElement>(Path))
                .GetProperty("content")
                .EnumerateArray(),
        ];

    private static Task<JsonElement> GetAsync(HttpClient client, string query) =>
        client.GetFromJsonAsync<JsonElement>(Path + query);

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
