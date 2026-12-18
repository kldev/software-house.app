using System.Net;
using System.Text.Json;
using SoftHouse.IntegrationTests.Shared;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.Sales.Application.ChangeOpportunityStage;
using SoftHouse.Sales.Domain;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Sales.Opportunities;

/// <summary>Opening, moving and listing opportunities over HTTP: endpoint, handler, database, projection.</summary>
public sealed class OpportunitiesTests(SalesHostFixture fixture) : IClassFixture<SalesHostFixture>
{
    private const string Path = "/api/sales/opportunities";

    [Fact]
    public async Task Opened_opportunity_moves_through_the_funnel_and_the_list_follows()
    {
        var seller = TestUser.With(Roles.Sales);
        using var client = fixture.Host.CreateClientFor(seller);
        // Right after registering: the client's projection need not be there yet.
        var clientId = await RegisterClientAsync(client, "Acme");

        var id = await OpenAsync(client, clientId);
        await MoveAsync(client, id, "Lead", "Qualified");
        await MoveAsync(client, id, "Qualified", "Proposal");

        await Eventually.AssertAsync(async () =>
        {
            var row = Assert.Single(await ListAsync(client));
            Assert.Equal(id, row.GetProperty("id").GetGuid());
            Assert.Equal("Online shop", row.GetProperty("title").GetString());
            Assert.Equal("Proposal", row.GetProperty("stage").GetString());
            Assert.Equal("Acme", row.GetProperty("client").GetProperty("name").GetString());
            Assert.Equal(seller.Id, row.GetProperty("salesperson").GetProperty("id").GetGuid());
            Assert.Equal("WebApplication", row.GetProperty("serviceKind").GetString());
            Assert.Equal(44_400.50m, row.GetProperty("estimatedValue").GetDecimal());
            Assert.Equal("PLN", row.GetProperty("currency").GetString());
            Assert.Equal("2026-04-01", row.GetProperty("plannedStart").GetString());
        });
    }

    [Fact]
    public async Task Of_simultaneous_changes_one_wins_and_the_rest_get_a_conflict()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        var id = await OpenAsync(client, await RegisterClientAsync(client, "Acme"));

        // ReSharper disable once AccessToDisposedClosure - every request is awaited before the client is disposed
        var responses = await Task.WhenAll(
            Enumerable.Range(0, 6).Select(_ => PostStageAsync(client, id, "Lead", "Qualified"))
        );

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        foreach (var refused in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            var problem = await ReadAsync(refused);
            Assert.Equal(nameof(ConflictException), problem.GetProperty("type").GetString());
            Assert.Equal(
                ChangeOpportunityStageHandler.MovedMessage(OpportunityStage.Qualified),
                problem.GetProperty("detail").GetString()
            );
        }
    }

    [Fact]
    public async Task Another_salesperson_is_forbidden_and_a_manager_is_not()
    {
        var seller = TestUser.With(Roles.Sales);
        using var owner = fixture.Host.CreateClientFor(seller);
        using var colleague = fixture.Host.CreateClientFor(Colleague(seller, Roles.Sales));
        using var manager = fixture.Host.CreateClientFor(Colleague(seller, Roles.SalesManager));
        var id = await OpenAsync(owner, await RegisterClientAsync(owner, "Acme"));

        var refused = await PostStageAsync(colleague, id, "Lead", "Qualified");

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        await MoveAsync(manager, id, "Lead", "Qualified");
    }

    [Fact]
    public async Task Another_organization_finds_neither_the_client_nor_the_opportunity()
    {
        using var ours = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        using var theirs = fixture.Host.CreateClientFor(TestUser.With(Roles.SalesManager));
        var clientId = await RegisterClientAsync(ours, "Acme");
        var id = await OpenAsync(ours, clientId);

        var opened = await PostOpenAsync(theirs, clientId);
        var moved = await PostStageAsync(theirs, id, "Lead", "Qualified");
        var missing = await PostStageAsync(ours, Guid.NewGuid(), "Lead", "Qualified");

        Assert.Equal(HttpStatusCode.NotFound, opened.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, moved.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        await Eventually.AssertAsync(async () => Assert.Single(await ListAsync(ours)));
        Assert.Empty(await ListAsync(theirs));
    }

    [Fact]
    public async Task List_is_newest_first_in_pages_and_filtered()
    {
        var seller = TestUser.With(Roles.Sales);
        var colleague = Colleague(seller, Roles.Sales);
        using var first = fixture.Host.CreateClientFor(seller);
        using var second = fixture.Host.CreateClientFor(colleague);
        var acme = await RegisterClientAsync(first, "Acme");
        var birch = await RegisterClientAsync(first, "Birch");
        var oldest = await OpenAsync(first, acme);
        var middle = await OpenAsync(first, birch);
        var newest = await OpenAsync(second, acme);
        await MoveAsync(first, middle, "Lead", "Negotiation");

        await Eventually.AssertAsync(async () =>
        {
            Assert.Equal([newest, middle, oldest], await IdsAsync(first, ""));
            Assert.Equal([middle], await IdsAsync(first, "?stage=Negotiation"));
        });

        Assert.Equal([newest, oldest], await IdsAsync(first, $"?clientId={acme}"));
        Assert.Equal([newest], await IdsAsync(first, $"?salespersonId={colleague.Id}"));
        Assert.Equal(
            [oldest],
            await IdsAsync(first, $"?stage=Lead&clientId={acme}&salespersonId={seller.Id}")
        );
        Assert.Equal([newest, middle], await IdsAsync(first, "?page=1&size=2"));
        Assert.Equal([oldest], await IdsAsync(first, "?page=2&size=2"));
    }

    [Fact]
    public async Task Closing_is_not_a_stage_to_move_to()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        var id = await OpenAsync(client, await RegisterClientAsync(client, "Acme"));

        var response = await PostStageAsync(client, id, "Lead", "Won");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Only_sales_roles_open_and_move()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.ProjectManager));

        var opened = await PostOpenAsync(client, Guid.NewGuid());
        var moved = await PostStageAsync(client, Guid.NewGuid(), "Lead", "Qualified");

        Assert.Equal(HttpStatusCode.Forbidden, opened.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, moved.StatusCode);
    }

    private static TestUser Colleague(TestUser user, string role) =>
        TestUser.With(role) with
        {
            OrganizationId = user.OrganizationId,
        };

    private static async Task<Guid> RegisterClientAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/sales/clients", new { name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadAsync(response)).GetProperty("clientId").GetGuid();
    }

    private static Task<HttpResponseMessage> PostOpenAsync(HttpClient client, Guid clientId) =>
        client.PostAsJsonAsync(
            Path,
            new
            {
                title = "Online shop",
                clientId,
                serviceKind = "WebApplication",
                estimatedValue = 44_400.50m,
                currency = "pln",
                plannedStart = "2026-04-01",
            }
        );

    private static async Task<Guid> OpenAsync(HttpClient client, Guid clientId)
    {
        var response = await PostOpenAsync(client, clientId);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadAsync(response)).GetProperty("opportunityId").GetGuid();
    }

    private static Task<HttpResponseMessage> PostStageAsync(
        HttpClient client,
        Guid id,
        string from,
        string to
    ) => client.PostAsJsonAsync($"{Path}/{id}/stage", new { from, to });

    private static async Task MoveAsync(HttpClient client, Guid id, string from, string to)
    {
        var response = await PostStageAsync(client, id, from, to);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(to, (await ReadAsync(response)).GetProperty("to").GetString());
    }

    private static async Task<IReadOnlyList<JsonElement>> ListAsync(
        HttpClient client,
        string query = ""
    ) =>
        [
            .. (await client.GetFromJsonAsync<JsonElement>(Path + query))
                .GetProperty("content")
                .EnumerateArray(),
        ];

    private static async Task<IEnumerable<Guid>> IdsAsync(HttpClient client, string query) =>
        (await ListAsync(client, query)).Select(row => row.GetProperty("id").GetGuid());

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();
}
